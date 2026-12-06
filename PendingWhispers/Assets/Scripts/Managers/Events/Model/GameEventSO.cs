using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Events/Game Event")]
public class GameEventSO : ScriptableObject
{
    private List<GameEventListener> listeners = new();

    /// <summary>
    /// Se lanza con CUALQUIER GameEventSO que se dispare. Sirve para que un sistema que persiste
    /// entre escenas (p. ej. CaseManager) escuche un evento sin depender de un GameEventListener
    /// de la escena, cuya respuesta apunta a objetos de esa escena que pueden haberse destruido.
    /// </summary>
    public static event Action<GameEventSO> AnyRaised;

    public void Raise()
    {
        for (int i = listeners.Count - 1; i >= 0; i--)
        {
            listeners[i].OnEventRaised();
        }

        AnyRaised?.Invoke(this);
    }

    public void RegisterListener(GameEventListener l)
    {
        if (!listeners.Contains(l)) listeners.Add(l);
    }

    public void UnregisterListener(GameEventListener l)
    {
        listeners.Remove(l);
    }
}