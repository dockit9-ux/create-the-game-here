extends SceneTree

const LIGHTMAP_OVERRIDE_KEY := "generate/lightmap_uv"
const LIGHTMAP_IMPORT_KEY := "meshes/light_baking"
const STATIC_LIGHTMAP_LABEL := "Static Lightmaps"

var _asset_count := 0
var _mesh_count := 0
var _override_count := 0
var _override_values: Dictionary = {}
var _errors: Array[String] = []


func _initialize() -> void:
    var art_root := ProjectSettings.globalize_path("res://art")
    var assets: Array[String] = []
    _collect_fbx_files(art_root, assets)

    for asset_path in assets:
        if not _is_static_environment_asset(asset_path, art_root):
            continue
        _asset_count += 1
        _normalize_sidecar(asset_path + ".import")

    if _asset_count == 0:
        _errors.append("No static environment FBX sidecars were found under res://art.")
    if _mesh_count == 0:
        _errors.append("No per-mesh subresources were found; refusing to claim UV override normalization.")

    var override_summary := JSON.stringify(_override_values)
    if not _errors.is_empty():
        for error_message in _errors:
            push_error("[EOTR][LIGHTMAP] " + error_message)
        printerr(
            "LIGHTMAP_SUBRESOURCE_NORMALIZATION=failed; " +
            "assets=%d; mesh_subresources=%d; removed=%d; values=%s; errors=%d" %
            [_asset_count, _mesh_count, _override_count, override_summary, _errors.size()]
        )
        quit(1)
        return

    print(
        "LIGHTMAP_SUBRESOURCE_NORMALIZATION=complete; " +
        "assets=%d; mesh_subresources=%d; removed=%d; values=%s" %
        [_asset_count, _mesh_count, _override_count, override_summary]
    )
    quit(0)


func _collect_fbx_files(directory_path: String, result: Array[String]) -> void:
    var directory := DirAccess.open(directory_path)
    if directory == null:
        _errors.append("Could not open art directory: " + directory_path)
        return

    directory.list_dir_begin()
    var entry := directory.get_next()
    while not entry.is_empty():
        if entry != "." and entry != "..":
            var child_path := directory_path.path_join(entry)
            if directory.current_is_dir():
                if not entry.begins_with("."):
                    _collect_fbx_files(child_path, result)
            elif entry.get_extension().to_lower() == "fbx":
                result.append(child_path)
        entry = directory.get_next()
    directory.list_dir_end()


func _is_static_environment_asset(asset_path: String, art_root: String) -> bool:
    var relative := asset_path.trim_prefix(art_root).replace("\\", "/").to_lower()
    var file_stem := asset_path.get_file().get_basename().to_lower()

    for excluded in [
        "/characters/",
        "/actors/",
        "/weapons/",
        "/source/",
        "/collision/"
    ]:
        if relative.contains(excluded):
            return false

    if file_stem.contains("collision"):
        return false

    for included in [
        "environment",
        "_chunk_",
        "terrain",
        "interior",
        "building",
        "architecture"
    ]:
        if file_stem.contains(included):
            return true

    return false


func _normalize_sidecar(sidecar_path: String) -> void:
    if not FileAccess.file_exists(sidecar_path):
        _errors.append("Missing import sidecar: " + sidecar_path)
        return

    var config := ConfigFile.new()
    var load_error := config.load(sidecar_path)
    if load_error != OK:
        _errors.append(
            "Could not parse import sidecar (%s): %s" %
            [error_string(load_error), sidecar_path]
        )
        return

    var light_baking_value: Variant = config.get_value(
        "params", LIGHTMAP_IMPORT_KEY, null
    )
    if light_baking_value == null or int(light_baking_value) != 1:
        _errors.append(
            STATIC_LIGHTMAP_LABEL + " must be set before mesh override normalization: " +
            sidecar_path
        )
        return

    var subresources_value: Variant = config.get_value("params", "_subresources", {})
    if typeof(subresources_value) != TYPE_DICTIONARY:
        _errors.append("Import _subresources is not a Dictionary: " + sidecar_path)
        return

    var subresources: Dictionary = subresources_value
    var meshes_value: Variant = subresources.get("meshes", {})
    if typeof(meshes_value) != TYPE_DICTIONARY:
        _errors.append("Import _subresources/meshes is not a Dictionary: " + sidecar_path)
        return

    var meshes: Dictionary = meshes_value
    var modified := false

    for mesh_id_variant in meshes.keys():
        var options_value: Variant = meshes[mesh_id_variant]
        if typeof(options_value) != TYPE_DICTIONARY:
            continue

        var options: Dictionary = options_value
        _mesh_count += 1
        if options.has(LIGHTMAP_OVERRIDE_KEY):
            var old_value := str(options[LIGHTMAP_OVERRIDE_KEY])
            _override_values[old_value] = int(_override_values.get(old_value, 0)) + 1
            options.erase(LIGHTMAP_OVERRIDE_KEY)
            meshes[mesh_id_variant] = options
            _override_count += 1
            modified = true

    if modified:
        subresources["meshes"] = meshes
        config.set_value("params", "_subresources", subresources)
        var save_error := config.save(sidecar_path)
        if save_error != OK:
            _errors.append(
                "Could not save normalized import sidecar (%s): %s" %
                [error_string(save_error), sidecar_path]
            )

    # Re-load the saved config so this step verifies the actual persisted value.
    var verify := ConfigFile.new()
    var verify_error := verify.load(sidecar_path)
    if verify_error != OK:
        _errors.append("Could not re-load normalized sidecar: " + sidecar_path)
        return

    var verify_subresources: Variant = verify.get_value("params", "_subresources", {})
    if typeof(verify_subresources) != TYPE_DICTIONARY:
        _errors.append("Normalized subresources no longer form a Dictionary: " + sidecar_path)
        return

    var verify_meshes: Dictionary = verify_subresources.get("meshes", {})
    for mesh_id_variant in verify_meshes.keys():
        var options_value: Variant = verify_meshes[mesh_id_variant]
        if typeof(options_value) == TYPE_DICTIONARY:
            var options: Dictionary = options_value
            if options.has(LIGHTMAP_OVERRIDE_KEY):
                _errors.append(
                    "Per-mesh Lightmap UV override remains after normalization: " +
                    sidecar_path + " / " + str(mesh_id_variant)
                )
