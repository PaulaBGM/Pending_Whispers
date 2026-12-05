using Inventory.Model;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DialogueNode
{
    public string id;

    public string speakerID;
    public TestimonyItemSO testimony;

    [Tooltip("Prueba que un personaje le da a Lyra en esta linea: se anade al diario y se muestra en una tarjeta. " +
             "Si text esta vacio, se muestra '<nombre> added to the journal.'")]
    public ItemSO giveItem;

    [TextArea(3, 6)]
    public string text;

    public string nextNodeID;
    public List<DialogueChoice> choices;
    public List<FlagSO> requiredFlags;
    public List<FlagSO> onEnterFlags;
    public List<GameEventSO> onEnterEvents;

    [Header("Presentación de pruebas")]
    public bool allowsEvidencePresentation;
    public List<DialogueEvidenceOption> evidenceOptions;
    [Tooltip("Nodo al que saltar si el ítem presentado no coincide con ninguna opción. Si se deja vacío, el jugador se queda en este nodo y puede volver a intentarlo.")]
    public string wrongEvidenceNodeID;
    [Tooltip("Mensaje de feedback (UIFeedbackManager) cuando el ítem presentado no es correcto.")]
    public string wrongEvidenceFeedback = "Eso no parece relevante ahora mismo.";

    [Header("Expression")]
    public DialogueExpression expression = DialogueExpression.Neutral;
}