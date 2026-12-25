using UnityEngine;
using UnityEngine.EventSystems;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Owner-only mobile loadout selector for the four supported infantry weapons.</summary>
    public sealed class TouchWeaponSelectButton : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private InfantryWeaponClass weaponClass;

        public void OnPointerClick(PointerEventData eventData)
        {
            NetworkInfantryWeapon[] weapons =
                FindObjectsByType<NetworkInfantryWeapon>(FindObjectsSortMode.None);
            foreach (NetworkInfantryWeapon weapon in weapons)
            {
                if (weapon == null || !weapon.IsSpawned || !weapon.IsOwner) continue;
                weapon.RequestWeaponClass(weaponClass);
                return;
            }
        }
    }
}
