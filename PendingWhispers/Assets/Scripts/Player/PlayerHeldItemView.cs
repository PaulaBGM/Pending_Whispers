using UnityEngine;
using Inventory;
using Inventory.Model;

/// <summary>
/// Pinta en la mano de Lyra el objeto de HeldItemState y permite soltarlo.
///
/// Montaje: en GO_Player_Main, hijo de LyraVisual llamado "HeldItem" con un SpriteRenderer
/// (Order in Layer por encima del de Lyra), colocado sobre la mano y asignado a heldRenderer.
///
/// - Clic derecho: suelta el objeto (vuelve al inventario; nunca se ha quitado de él).
/// - Si el objeto sale del inventario (consumido, partida cargada...), se suelta solo.
/// </summary>
public class PlayerHeldItemView : MonoBehaviour
{
    [SerializeField] private SpriteRenderer heldRenderer;

    private InventorySO subscribedInventory;

    private void OnEnable()
    {
        HeldItemState.OnChanged += Refresh;
        TrySubscribeInventory();
        Refresh(HeldItemState.Current);
    }

    private void OnDisable()
    {
        HeldItemState.OnChanged -= Refresh;

        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged -= HandleInventoryChanged;
        subscribedInventory = null;
    }

    private void Start()
    {
        // InventoryRuntime puede despertar después que el jugador.
        TrySubscribeInventory();
    }

    private void Update()
    {
        // Cancelar: clic derecho, solo en juego (no con diario, diálogo o pausa abiertos).
        if (HeldItemState.IsHolding && !InteractionBlocker.IsBlocked && Input.GetMouseButtonDown(1))
            HeldItemState.Clear();
    }

    private void TrySubscribeInventory()
    {
        if (subscribedInventory != null || InventoryRuntime.Instance == null)
            return;

        subscribedInventory = InventoryRuntime.Instance.GetInventory();
        if (subscribedInventory != null)
            subscribedInventory.OnInventoryChanged += HandleInventoryChanged;
    }

    private void HandleInventoryChanged()
    {
        if (HeldItemState.IsHolding && !subscribedInventory.Contains(HeldItemState.Current))
            HeldItemState.Clear();
    }

    private void Refresh(ObjectItemSO item)
    {
        if (heldRenderer == null)
            return;

        heldRenderer.sprite = item != null ? item.ItemImage : null;
        heldRenderer.enabled = item != null;
    }
}