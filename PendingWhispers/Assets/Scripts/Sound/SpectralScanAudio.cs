using System.Collections;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;
using STOP_MODE = FMOD.Studio.STOP_MODE;

public class SpectralScanAudio : MonoBehaviour
{
    [SerializeField] private EventReference scanSound;

    [Tooltip("Segundos que suena el sonar antes de cortarse. 0 = hasta que termine la onda.")]
    [SerializeField] private float soundDuration = 2f;

    private EventInstance scanInstance;
    private Coroutine stopRoutine;

    public void PlayScanSound()
    {
        // Si quedaba una instancia anterior sonando, se corta antes de crear otra
        // (si no, la vieja se pierde y se queda sonando de fondo para siempre).
        StopScanSound();

        scanInstance = RuntimeManager.CreateInstance(scanSound);
        scanInstance.start();

        if (soundDuration > 0f && isActiveAndEnabled)
            stopRoutine = StartCoroutine(StopAfter(soundDuration));
    }

    public void StopScanSound()
    {
        if (stopRoutine != null)
        {
            StopCoroutine(stopRoutine);
            stopRoutine = null;
        }

        if (scanInstance.isValid())
        {
            scanInstance.stop(STOP_MODE.ALLOWFADEOUT);
            scanInstance.release();
        }

        scanInstance.clearHandle();
    }

    private IEnumerator StopAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        stopRoutine = null;
        StopScanSound();
    }

    // La onda se desactiva sola al terminar, pero tambien puede apagarse por un cambio de escena:
    // en cualquier caso el sonido se corta.
    private void OnDisable() => StopScanSound();
    private void OnDestroy() => StopScanSound();
}
