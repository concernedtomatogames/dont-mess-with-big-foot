using System;
using UnityEditor;
using Object = UnityEngine.Object;

namespace DontMess.Editor
{
    /// <summary>Fills in serialized fields from code, the way dragging objects into the inspector does.</summary>
    public static class Fields
    {
        public static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, string value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, int value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, float value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, UnityEngine.Color value)
        {
            var serialized = new SerializedObject(target);
            Find(serialized, field).colorValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, UnityEngine.Vector3[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty list = Find(serialized, field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).vector3Value = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, params Object[] values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty list = Find(serialized, field);
            list.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Without this, renaming a field would leave it empty without any warning.
        static SerializedProperty Find(SerializedObject serialized, string field) =>
            serialized.FindProperty(field)
            ?? throw new ArgumentException(serialized.targetObject.GetType().Name + " has no serialized field " + field);
    }
}
