
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FMODUnity;
using FMOD;

[CustomEditor(typeof(UIT_ButtonSounds))]
public class UIT_ButtonSoundsEditor : Editor
{
    private class ParameterInfo
    {
        public string name;
        public List<string> labels = new List<string>();
    }

    private readonly Dictionary<string, List<ParameterInfo>> cache = new();

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawPropertiesExcluding(serializedObject, "overrides");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Botones concretos", EditorStyles.boldLabel);

        SerializedProperty overrides =
            serializedObject.FindProperty("overrides");

        for (int i = 0; i < overrides.arraySize; i++)
        {
            SerializedProperty element = overrides.GetArrayElementAtIndex(i);

            SerializedProperty buttonName =
                element.FindPropertyRelative("buttonName");

            SerializedProperty clickEvent =
                element.FindPropertyRelative("clickEvent");

            SerializedProperty parameterName =
                element.FindPropertyRelative("clickParameterName");

            SerializedProperty clickLabel =
                element.FindPropertyRelative("clickLabel");

            SerializedProperty mute =
                element.FindPropertyRelative("mute");

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUILayout.BeginHorizontal();

            element.isExpanded = EditorGUILayout.Foldout(
                element.isExpanded,
                string.IsNullOrEmpty(buttonName.stringValue)
                    ? $"Override {i}"
                    : buttonName.stringValue,
                true
            );

            if (GUILayout.Button("-", GUILayout.Width(25)))
            {
                overrides.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }

            EditorGUILayout.EndHorizontal();

            if (element.isExpanded)
            {
                EditorGUI.indentLevel++;

                EditorGUILayout.PropertyField(buttonName);
                EditorGUILayout.PropertyField(clickEvent);

                List<ParameterInfo> parameters =
                    GetParameters(clickEvent);

                if (parameters.Count == 0)
                {
                    EditorGUILayout.HelpBox(
                        "No se han encontrado parámetros Label en este evento. " +
                        "Comprueba que el evento esté asignado y que sus bancos estén disponibles.",
                        MessageType.Info
                    );

                    parameterName.stringValue = "";
                    clickLabel.stringValue = "";
                }
                else
                {
                    string[] parameterOptions = new string[parameters.Count];

                    for (int p = 0; p < parameters.Count; p++)
                        parameterOptions[p] = parameters[p].name;

                    int selectedParameter = parameters.FindIndex(
                        p => p.name == parameterName.stringValue
                    );

                    if (selectedParameter < 0)
                        selectedParameter = 0;

                    selectedParameter = EditorGUILayout.Popup(
                        "Label Parameter",
                        selectedParameter,
                        parameterOptions
                    );

                    ParameterInfo currentParameter =
                        parameters[selectedParameter];

                    parameterName.stringValue = currentParameter.name;

                    string[] labelOptions =
                        currentParameter.labels.ToArray();

                    int selectedLabel = currentParameter.labels.IndexOf(
                        clickLabel.stringValue
                    );

                    if (selectedLabel < 0)
                        selectedLabel = 0;

                    selectedLabel = EditorGUILayout.Popup(
                        "Click Label",
                        selectedLabel,
                        labelOptions
                    );

                    clickLabel.stringValue =
                        currentParameter.labels[selectedLabel];
                }

                EditorGUILayout.PropertyField(mute);

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(3);
        }

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("+"))
            overrides.InsertArrayElementAtIndex(overrides.arraySize);

        EditorGUILayout.EndHorizontal();

        serializedObject.ApplyModifiedProperties();
    }

    
private List<ParameterInfo> GetParameters(SerializedProperty eventProperty)
{
    string path = eventProperty
        .FindPropertyRelative("Path")
        .stringValue;

    if (string.IsNullOrEmpty(path))
        return new List<ParameterInfo>();

    if (cache.TryGetValue(path, out var cached))
        return cached;

    List<ParameterInfo> result = new List<ParameterInfo>();

    try
    {
        EditorUtils.LoadPreviewBanks();

        FMOD.Studio.System studioSystem = EditorUtils.System;

        FMOD.RESULT eventResult =
            studioSystem.getEvent(
                path,
                out FMOD.Studio.EventDescription description
            );

        if (eventResult != FMOD.RESULT.OK)
            return result;

        description.getParameterDescriptionCount(out int count);

        for (int i = 0; i < count; i++)
        {
            FMOD.RESULT parameterResult =
                description.getParameterDescriptionByIndex(
                    i,
                    out FMOD.Studio.PARAMETER_DESCRIPTION parameter
                );

            if (parameterResult != FMOD.RESULT.OK)
                continue;

            // Comprobar si el parámetro es de tipo Label.
            if ((parameter.flags & FMOD.Studio.PARAMETER_FLAGS.LABELED) == 0)
                continue;

            ParameterInfo info = new ParameterInfo
            {
                name = parameter.name
            };

            int maxLabels = Mathf.RoundToInt(parameter.maximum);

            for (int j = 0; j <= maxLabels; j++)
            {
                FMOD.RESULT labelResult =
                    description.getParameterLabelByIndex(
                        i,
                        j,
                        out string label
                    );

                if (labelResult == FMOD.RESULT.OK)
                    info.labels.Add(label);
            }

            if (info.labels.Count > 0)
                result.Add(info);
        }
    }
    catch (System.Exception exception)
    {
        UnityEngine.Debug.LogWarning("[UIT_ButtonSoundsEditor] Error leyendo Labels FMOD: " + exception.Message);
    }

    cache[path] = result;
    return result;
}

}
