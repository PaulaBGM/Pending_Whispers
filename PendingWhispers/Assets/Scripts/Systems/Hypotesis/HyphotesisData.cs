using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Cases/Hypothesis")]
public class HypothesisData : ScriptableObject
{
    public string hypothesisID;

    public List<string> textParts;

    public List<HypothesisSlotDefinition> slots;

    public List<string> correctAnswers;

    [Header("Flags propias del caso (opcional)")]
    [Tooltip("Flag que se activa si la hipótesis es correcta. Vacío = la flag por defecto del controlador.")]
    public FlagSO correctFlag;

    [Tooltip("Flag que se activa si la hipótesis es incorrecta. Vacío = la flag por defecto del controlador.")]
    public FlagSO wrongFlag;
}