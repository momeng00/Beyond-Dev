using CarouselUI;
using TMPro;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CarouselUIElement))]
public sealed class CarouselUIElementEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        DrawPropertiesExcluding(serializedObject, "_optionsObjects", "_optionActions");

        SerializedProperty options = serializedObject.FindProperty("_optionsObjects");
        SerializedProperty actions = serializedObject.FindProperty("_optionActions");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("옵션별 실행", EditorStyles.boldLabel);

        bool changedStructure = DrawExtraActionsRepair(options, actions);
        if (!changedStructure)
        {
            for (int i = 0; i < options.arraySize; i++)
            {
                if (!DrawOption(options, actions, i))
                    continue;

                changedStructure = true;
                break;
            }
        }

        if (!changedStructure)
        {
            for (int i = options.arraySize; i < actions.arraySize; i++)
            {
                EditorGUILayout.PropertyField(actions.GetArrayElementAtIndex(i),
                    new GUIContent($"[{i}] 연결되지 않은 이벤트"), true);
            }

            using (new EditorGUI.DisabledScope(options.arraySize != actions.arraySize))
            {
                if (GUILayout.Button("옵션 추가"))
                {
                    AddEmptyOptions(options, options.arraySize + 1);
                    AddEmptyActions(actions, options.arraySize);
                    changedStructure = true;
                }
            }
        }

        serializedObject.ApplyModifiedProperties();
        if (changedStructure)
            Repaint();
    }

    private static bool DrawExtraActionsRepair(SerializedProperty options, SerializedProperty actions)
    {
        if (actions.arraySize <= options.arraySize)
            return false;

        int extraCount = actions.arraySize - options.arraySize;
        EditorGUILayout.HelpBox(
            $"옵션보다 이벤트가 {extraCount}개 많습니다. 연결되지 않은 이벤트는 아래에 보존됩니다.",
            MessageType.Warning);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("빈 옵션 칸 추가"))
            {
                AddEmptyOptions(options, actions.arraySize);
                return true;
            }

            if (GUILayout.Button($"남은 이벤트 {extraCount}개 삭제"))
            {
                actions.arraySize = options.arraySize;
                return true;
            }
        }

        return false;
    }

    // 한 옵션의 오브젝트와 확정할 때 실행할 이벤트를 함께 표시한다.
    private static bool DrawOption(SerializedProperty options, SerializedProperty actions, int index)
    {
        SerializedProperty option = options.GetArrayElementAtIndex(index);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            GameObject optionObject = option.objectReferenceValue as GameObject;
            EditorGUILayout.LabelField($"[{index}] {GetOptionLabel(optionObject)}", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(option, new GUIContent("옵션 오브젝트"));

            if (index < actions.arraySize)
            {
                EditorGUILayout.PropertyField(actions.GetArrayElementAtIndex(index),
                    new GUIContent("확정 시 실행"), true);
            }
            else
            {
                EditorGUILayout.LabelField("아직 이벤트 칸이 없습니다.");
                if (GUILayout.Button(new GUIContent("이벤트 준비", "부족한 이벤트 칸을 빈 상태로 추가합니다.")))
                {
                    AddEmptyActions(actions, options.arraySize);
                    return true;
                }
            }

            bool paired = options.arraySize == actions.arraySize;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!paired || index == 0))
                {
                    if (GUILayout.Button("위로"))
                    {
                        MoveOption(options, actions, index, index - 1);
                        return true;
                    }
                }

                using (new EditorGUI.DisabledScope(!paired || index == options.arraySize - 1))
                {
                    if (GUILayout.Button("아래로"))
                    {
                        MoveOption(options, actions, index, index + 1);
                        return true;
                    }
                }

                using (new EditorGUI.DisabledScope(!paired))
                {
                    if (GUILayout.Button("삭제"))
                    {
                        RemoveOption(options, actions, index);
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static string GetOptionLabel(GameObject option)
    {
        if (option == null)
            return "옵션 미지정";

        TMP_Text text = option.GetComponent<TMP_Text>();
        if (text == null)
            text = option.GetComponentInChildren<TMP_Text>(true);

        if (text != null && !string.IsNullOrWhiteSpace(text.text))
            return text.text.Trim().Replace('\r', ' ').Replace('\n', ' ');

        return option.name;
    }

    private static void MoveOption(SerializedProperty options, SerializedProperty actions, int from, int to)
    {
        options.MoveArrayElement(from, to);
        actions.MoveArrayElement(from, to);
    }

    private static void RemoveOption(SerializedProperty options, SerializedProperty actions, int index)
    {
        // Object 참조 배열도 한 번의 삭제로 길이가 줄어들도록 먼저 비운다.
        options.GetArrayElementAtIndex(index).objectReferenceValue = null;
        options.DeleteArrayElementAtIndex(index);
        actions.DeleteArrayElementAtIndex(index);
    }

    private static void AddEmptyOptions(SerializedProperty options, int count)
    {
        int firstNewIndex = options.arraySize;
        options.arraySize = count;
        for (int i = firstNewIndex; i < count; i++)
            options.GetArrayElementAtIndex(i).objectReferenceValue = null;
    }

    private static void AddEmptyActions(SerializedProperty actions, int count)
    {
        int firstNewIndex = actions.arraySize;
        actions.arraySize = count;
        for (int i = firstNewIndex; i < count; i++)
        {
            // Unity 배열 확장이 직전 항목을 복제해도 리스너는 새 칸으로 복사하지 않는다.
            actions.GetArrayElementAtIndex(i)
                .FindPropertyRelative("m_PersistentCalls.m_Calls").ClearArray();
        }
    }
}
