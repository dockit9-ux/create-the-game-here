using UnityEngine;
using EchoesOfTheRift.Localization;
using EchoesOfTheRift.World;

namespace EchoesOfTheRift.Shops
{
    [DisallowMultipleComponent]
    public sealed class ShopkeeperInteractable : MonoBehaviour, IWorldInteractable
    {
        [SerializeField] private ShopRole role;
        [SerializeField] private string nameArabic = "تاجر";
        [SerializeField] private string nameEnglish = "Shopkeeper";

        public void Configure(ShopRole shopRole, string arabicName, string englishName)
        {
            role = shopRole;
            nameArabic = arabicName;
            nameEnglish = englishName;
        }

        public bool CanInteract(GameObject interactor)
        {
            PlayerEquipmentShopController shop = interactor != null
                ? interactor.GetComponentInParent<PlayerEquipmentShopController>() : null;
            return shop != null && !shop.IsOpen;
        }

        public string GetPrompt(GameObject interactor)
        {
            string roleName = role == ShopRole.Blacksmith
                ? GameLocale.Text("حداد", "Blacksmith")
                : role == ShopRole.Herbalist
                    ? GameLocale.Text("عشّاب", "Herbalist")
                    : GameLocale.Text("تاجر", "Trader");
            return GameLocale.Text("تحدث مع ", "Talk to ") +
                GameLocale.Text(nameArabic, nameEnglish) + " • " + roleName;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            interactor.GetComponentInParent<PlayerEquipmentShopController>()
                ?.OpenShop(role, GameLocale.Text(nameArabic, nameEnglish));
        }
    }
}