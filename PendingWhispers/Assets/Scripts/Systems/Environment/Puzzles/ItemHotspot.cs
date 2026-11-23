using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Inventory;
using Inventory.Model;

/// <summary>
/// Punto del escenario sobre el que se usa un objeto del inventario (puerta + llave, etc.).
///
/// Montaje: GameObject en la capa "Interactable" con un Collider2D y este componente.
/// Flujo:
/// - Sin objeto en la mano  -> muestra examineText.
/// - Ya resuelto (solvedFlag) -> muestra alreadySolvedText.
/// - Objeto aceptado        -> aplica la regla: flag, consumir, texto, evento. Vacía la mano.
/// - Objeto equivocado      -> muestra wrongItemText. El objeto se queda en la mano.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class ItemHotspot : MonoBehaviour, IInteractable, IHighlightable, IItemTarget
{
    [Serializable]
    public class ItemUseRule
    {
        [Tooltip("Objeto que acepta este hotspot.")]
        public ObjectItemSO acceptedItem;

        [Tooltip("Si se marca, el objeto desaparece del inventario al usarlo.")]
        public bool consumeItem = true;

        [Tooltip("Flag que se activa al usar el objeto (opcional).")]
        public FlagSO flagToAdd;

        [TextArea]
        public string successText;

        [Tooltip("Para cualquier otra cosa: activar un GameObject, lanzar un GameEventSO, animación...")]
        public UnityEvent onUsed;
    }

    [Header("Rules")]
    [SerializeField] private List<ItemUseRule> rules = new();

    [Header("Persistence")]
    [Tooltip("Se activa al resolver el hotspot. Si ya está activo, el hotspot cuenta como resuelto " +
             "(también tras cambiar de escena o cargar partida). Cada hotspot necesita el suyo.")]
    [SerializeField] private FlagSO solvedFlag;

    [Tooltip("Si se marca, el hotspot desaparece al resolverse (p. ej. el candado ya abierto deja paso a las escaleras).")]
    [SerializeField] private bool hideWhenSolved;

    [Header("Texts")]
    [TextArea, SerializeField] private string examineText;
    [TextArea, SerializeField] private string wrongItemText = "That doesn't work here.";
    [TextArea, SerializeField] private string alreadySolvedText;

    [Header("Highlight")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color highlightColor = new Color32(0xAC, 0x73, 0xEC, 0xFF); // #AC73EC

    private Color originalColor;
    private bool isHighlighted;

    private bool IsSolved =>
        solvedFlag != null && GameProgress.Instance != null && GameProgress.Instance.HasFlag(solvedFlag);

    private void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;

        if (solvedFlag == null)
            Debug.LogWarning($"[ItemHotspot] '{name}' no tiene solvedFlag: se podrá resolver otra vez al recargar la escena.", this);
    }

    private void Start()
    {
        // En Start y no en Awake: al cargar partida los flags se restauran después del Awake de la escena.
        if (hideWhenSolved && IsSolved)
            gameObject.SetActive(false);
    }

    public void Interact(PlayerController_Actions player)
    {
        if (IsSolved)
        {
            ShowText(alreadySolvedText);
            return;
        }

        ObjectItemSO held = HeldItemState.Current;

        if (held == null)
        {
            ShowText(examineText);
            return;
        }

        ItemUseRule rule = FindRule(held);
        if (rule == null)
        {
            ShowText(wrongItemText);
            return;
        }

        Apply(rule, player);
    }

    private ItemUseRule FindRule(ObjectItemSO item)
    {
        foreach (var rule in rules)
            if (rule.acceptedItem == item)
                return rule;
        return null;
    }

    private void Apply(ItemUseRule rule, PlayerController_Actions player)
    {
        Debug.Log($"[ItemHotspot] '{rule.acceptedItem.Name}' usado en '{name}'.", this);

        HeldItemState.Clear();

        if (rule.consumeItem && !player.Inventory.RemoveItem(rule.acceptedItem))
            Debug.LogWarning($"[ItemHotspot] '{rule.acceptedItem.name}' no estaba en el inventario.", this);

        if (rule.flagToAdd != null)
            GameProgress.Instance.AddFlag(rule.flagToAdd);

        if (solvedFlag != null)
            GameProgress.Instance.AddFlag(solvedFlag);

        ShowText(rule.successText);
        rule.onUsed?.Invoke();

        if (hideWhenSolved)
            gameObject.SetActive(false);
    }

    private static void ShowText(string text)
    {
        if (!string.IsNullOrEmpty(text))
            UIGameEvents.OnDialogue?.Invoke(text);
    }

    // =========================
    // IInteractable / IHighlightable
    // =========================
    public Transform GetTransform() => transform;

    public void SetHighlight(bool value)
    {
        if (spriteRenderer == null || value == isHighlighted)
            return;

        spriteRenderer.color = value ? highlightColor : originalColor;
        isHighlighted = value;
    }
}