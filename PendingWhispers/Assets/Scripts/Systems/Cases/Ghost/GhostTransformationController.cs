using System.Collections.Generic;
using UnityEngine;
using FMODUnity;

public class GhostTransformationController : MonoBehaviour
{
    [SerializeField] private FlagSO correctHypothesisFlag;
    [SerializeField] private FlagSO transformedFlag;
    [SerializeField] private Animator animator;
    [SerializeField] private EventReference transformationEvent;

    [Tooltip("Dialogos que, al terminar, transforman al fantasma (p. ej. Revelation). " +
             "Vacio = comportamiento antiguo: se intenta al acabar cualquier dialogo.")]
    [SerializeField] private List<DialogueData> transformationDialogues = new();

    [Tooltip("Estado del Animator con el fantasma ya transformado (p. ej. GhostCase1_Transformation). " +
             "Al cargar la escena con el flag de transformado, se salta directamente a su ultimo frame.")]
    [SerializeField] private string transformedStateName;

    [Header("Cambio previo (opcional)")]
    [Tooltip("Flag que provoca un cambio de animacion antes de la transformacion " +
             "(p. ej. C2_NAME_SPOKEN: Perdu recupera la cara). Vacio = no se usa.")]
    [SerializeField] private FlagSO intermediateFlag;
    [Tooltip("Trigger del Animator que se lanza al conseguir ese flag (p. ej. HasFace).")]
    [SerializeField] private string intermediateTrigger = "HasFace";
    [Tooltip("Estado del Animator ya cambiado (p. ej. C2_Pardu_WithFace_Anim). " +
             "Al cargar la escena con el flag, se pone directamente en ese estado.")]
    [SerializeField] private string intermediateStateName;

    private bool listeningForIntermediate;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
    }

    private void Start()
    {
        if (RestoreTransformedState())
            return;

        SetupIntermediateChange();
    }

    private void OnDestroy()
    {
        StopListeningForIntermediate();
    }

    // ---------------- CAMBIO PREVIO (p. ej. recuperar la cara) ----------------

    private void SetupIntermediateChange()
    {
        if (intermediateFlag == null || GameProgress.Instance == null || animator == null)
            return;

        // Ya tenia el flag (partida cargada o escena revisitada): aparece directamente cambiado.
        if (GameProgress.Instance.HasFlag(intermediateFlag))
        {
            if (!string.IsNullOrEmpty(intermediateStateName))
                animator.Play(intermediateStateName, 0, 0f);
            return;
        }

        GameProgress.Instance.OnFlagAdded += HandleFlagAdded;
        listeningForIntermediate = true;
    }

    private void HandleFlagAdded(FlagSO flag)
    {
        if (flag != intermediateFlag)
            return;

        StopListeningForIntermediate();

        if (animator != null && !string.IsNullOrEmpty(intermediateTrigger))
            animator.SetTrigger(intermediateTrigger);
    }

    private void StopListeningForIntermediate()
    {
        if (!listeningForIntermediate)
            return;

        if (GameProgress.Instance != null)
            GameProgress.Instance.OnFlagAdded -= HandleFlagAdded;

        listeningForIntermediate = false;
    }

    /// <summary>
    /// Si la transformacion ya ocurrio (flag guardado), el NPC aparece transformado,
    /// sin repetir la animacion ni el sonido.
    /// </summary>
    /// <returns>True si el fantasma ya estaba transformado.</returns>
    private bool RestoreTransformedState()
    {
        if (transformedFlag == null || GameProgress.Instance == null)
            return false;

        if (!GameProgress.Instance.HasFlag(transformedFlag))
            return false;

        if (animator != null && !string.IsNullOrEmpty(transformedStateName))
            animator.Play(transformedStateName, 0, 1f);

        return true;
    }

    public void TryTransform(DialogueData endedDialogue)
    {
        if (transformationDialogues != null && transformationDialogues.Count > 0 &&
            (endedDialogue == null || !transformationDialogues.Contains(endedDialogue)))
            return;

        if (correctHypothesisFlag == null || GameProgress.Instance == null)
            return;

        if (!GameProgress.Instance.HasFlag(correctHypothesisFlag))
            return;

        // El flag de transformado lo pone SOLO este metodo. Si un dialogo lo anade antes de
        // terminar, aqui se cree que ya estaba transformado y no se transforma nunca.
        if (transformedFlag != null &&
            GameProgress.Instance.HasFlag(transformedFlag))
            return;

        if (animator != null)
            animator.SetTrigger("Transformation");
        RuntimeManager.PlayOneShot(transformationEvent, transform.position);

        if (transformedFlag != null)
            GameProgress.Instance.AddFlag(transformedFlag);
    }
}
