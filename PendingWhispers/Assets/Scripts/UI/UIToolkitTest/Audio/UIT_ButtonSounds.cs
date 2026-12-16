
using System;
using System.Collections.Generic;
using FMODUnity;
using UnityEngine;
using UnityEngine.UIElements;

public class UIT_ButtonSounds : MonoBehaviour
{
    [Serializable]
    private class ButtonSoundOverride
    {
        [Tooltip("Nombre del botón en el UXML.")]
        public string buttonName;

        [Tooltip("Evento que suena al pulsarlo en lugar del de por defecto.")]
        public EventReference clickEvent;

        [Tooltip("Nombre del parámetro Label del evento FMOD.")]
        public string clickParameterName;

        [Tooltip("Label seleccionado del parámetro.")]
        public string clickLabel;

        [Tooltip("Marcado: este botón no suena.")]
        public bool mute;
    }

    [SerializeField] private UIDocument document;

    [Header("Por defecto")]
    [SerializeField] private EventReference clickEvent;

    [Tooltip("Opcional: vacío = sin sonido al pasar el ratón.")]
    [SerializeField] private EventReference hoverEvent;

    [SerializeField] private EventReference mapButtonHoverEvent;

    [Header("Botones concretos")]
    [SerializeField] private List<ButtonSoundOverride> overrides = new();

    [Header("Depuración")]
    [SerializeField] private bool logPlays = false;

    [SerializeField] private EventReference mapButtonClickEvent;

    private const int ScanInterval = 15;

    private VisualElement root;

    private readonly Dictionary<string, ButtonSoundOverride> overridesByName = new();
    private readonly Dictionary<Button, Action> clickHandlers = new();
    private readonly Dictionary<Button, EventCallback<PointerEnterEvent>> hoverHandlers = new();
    private readonly List<Button> scratch = new();

    private int nextScanFrame;
    private bool loggedBind;

    private void Reset()
    {
        document = GetComponent<UIDocument>();
    }

    private void OnEnable()
    {
        if (document == null)
            document = GetComponent<UIDocument>();

        overridesByName.Clear();

        foreach (var entry in overrides)
        {
            if (entry != null && !string.IsNullOrEmpty(entry.buttonName))
                overridesByName[entry.buttonName] = entry;
        }

        nextScanFrame = 0;
    }

    private void OnDisable() => UnhookAll();

    private void LateUpdate()
    {
        if (document == null)
            return;

        VisualElement currentRoot = document.rootVisualElement;

        if (currentRoot != root)
        {
            UnhookAll();
            root = currentRoot;
            nextScanFrame = 0;
        }

        if (root == null || Time.frameCount < nextScanFrame)
            return;

        nextScanFrame = Time.frameCount + ScanInterval;
        ScanButtons();
    }

    private void ScanButtons()
    {
        scratch.Clear();
        root.Query<Button>().ToList(scratch);

        foreach (Button button in scratch)
        {
            if (clickHandlers.ContainsKey(button))
                continue;

            Button captured = button;

            Action onClick = () => OnButtonClicked(captured);
            captured.clicked += onClick;
            clickHandlers[captured] = onClick;

            EventReference selectedHoverEvent =
                captured.ClassListContains("button-mapmenu")
                    ? mapButtonHoverEvent
                    : hoverEvent;

            if (!selectedHoverEvent.IsNull)
            {
                EventCallback<PointerEnterEvent> onHover =
                    evt => Play(selectedHoverEvent, captured);

                captured.RegisterCallback(onHover);
                hoverHandlers[captured] = onHover;
            }
        }

        Debug.Log($"[UIT_ButtonSounds] Botones registrados: {clickHandlers.Count}", this);
    }

    private void UnhookAll()
    {
        foreach (var pair in clickHandlers)
        {
            if (pair.Key != null)
                pair.Key.clicked -= pair.Value;
        }

        foreach (var pair in hoverHandlers)
            pair.Key?.UnregisterCallback(pair.Value);

        clickHandlers.Clear();
        hoverHandlers.Clear();
        root = null;
    }

    private void OnButtonClicked(Button button)
    {
        EventReference sound = clickEvent;

        if (!string.IsNullOrEmpty(button.name) &&
            overridesByName.TryGetValue(button.name, out var entry))
        {
            if (entry.mute)
                return;

            if (!entry.clickEvent.IsNull)
                sound = entry.clickEvent;

            if (!string.IsNullOrEmpty(entry.clickParameterName) &&
                !string.IsNullOrEmpty(entry.clickLabel))
            {
                PlayWithLabel(sound, button, entry.clickParameterName, entry.clickLabel);
                return;
            }
        }

        Play(sound, button);
    }

    private void OnButtonHovered(Button button)
    {
        if (button.enabledInHierarchy)
            Play(hoverEvent, button);
    }

    private void Play(EventReference sound, Button button)
    {
        if (sound.IsNull)
            return;

        if (logPlays)
            Debug.Log($"[UIT_ButtonSounds] {button.name} -> {sound}", this);

        RuntimeManager.PlayOneShot(sound);
    }

    private void PlayWithLabel(
        EventReference sound,
        Button button,
        string parameterName,
        string label)
    {
        if (sound.IsNull)
            return;

        if (logPlays)
            Debug.Log(
                $"[UIT_ButtonSounds] {button.name} -> {sound} -> {parameterName}: {label}",
                this
            );

        FMOD.Studio.EventInstance instance =
            RuntimeManager.CreateInstance(sound);

        FMOD.RESULT parameterResult =
            instance.setParameterByNameWithLabel(parameterName, label);

        if (parameterResult != FMOD.RESULT.OK)
        {
            Debug.LogError(
                $"[UIT_ButtonSounds] No se pudo establecer el parámetro '{parameterName}' " +
                $"con el Label '{label}'. Error: {parameterResult}",
                this
            );

            instance.release();
            return;
        }

        instance.start();
        instance.release();
    }
}
