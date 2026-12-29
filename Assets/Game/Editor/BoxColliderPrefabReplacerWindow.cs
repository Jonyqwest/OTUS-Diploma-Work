using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.EditorTools
{
    public sealed class BoxColliderPrefabReplacerWindow : EditorWindow
    {
        private GameObject _replacementPrefab;
        private Vector3 _targetSize = new Vector3(1f, 1f, 1f);
        private float _sizeTolerance = 0.01f;
        private bool _includeInactive = true;
        private bool _copySourceLocalScale;
        private string _namePrefix = string.Empty;

        [MenuItem("Tools/Level Design/Замена BoxCollider на префаб")]
        public static void Open()
        {
            GetWindow<BoxColliderPrefabReplacerWindow>("Замена боксов префабом");
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Параметры замены", EditorStyles.boldLabel);

            _replacementPrefab = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent("Префаб замены", "Префаб модели, которым будут заменены примитивы."),
                _replacementPrefab, typeof(GameObject), false);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Искать объекты с BoxCollider размером:", EditorStyles.miniLabel);
            _targetSize = EditorGUILayout.Vector3Field("Ширина X / Высота Y / Длина Z", _targetSize);
            _sizeTolerance = Mathf.Max(0f, EditorGUILayout.FloatField("Допуск размера", _sizeTolerance));
            _includeInactive = EditorGUILayout.Toggle("Включать неактивные", _includeInactive);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Параметры нового объекта", EditorStyles.boldLabel);
            _copySourceLocalScale = EditorGUILayout.Toggle(
                new GUIContent("Копировать LocalScale источника",
                    "Выключено: префаб ставится с собственным масштабом. Включено: масштаб исходного примитива копируется в префаб."),
                _copySourceLocalScale);
            _namePrefix = EditorGUILayout.TextField("Префикс имени (необязательно)", _namePrefix);

            EditorGUILayout.HelpBox(
                "Размеры сравниваются с учётом масштаба родителя: размер BoxCollider × абсолютный LossyScale объекта. " +
                "Центр нового объекта ставится в центр BoxCollider. Заменённые объекты можно вернуть через Ctrl+Z.",
                MessageType.Info);

            List<GameObject> matches = FindMatchingObjects();
            EditorGUILayout.LabelField("Найдено объектов для замены:", matches.Count.ToString(), EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(_replacementPrefab == null || matches.Count == 0))
            {
                if (GUILayout.Button($"Заменить ({matches.Count})", GUILayout.Height(34f)))
                    ReplaceObjects(matches);
            }

            if (_replacementPrefab == null)
                EditorGUILayout.HelpBox("Выберите префаб замены.", MessageType.Warning);
        }

        private List<GameObject> FindMatchingObjects()
        {
            var result = new List<GameObject>();
            var seenObjects = new HashSet<GameObject>();
            FindObjectsInactive includeInactive = _includeInactive
                ? FindObjectsInactive.Include
                : FindObjectsInactive.Exclude;

            BoxCollider[] boxes = Object.FindObjectsByType<BoxCollider>(includeInactive, FindObjectsSortMode.None);
            foreach (BoxCollider box in boxes)
            {
                if (box == null || !IsSceneObject(box.gameObject))
                    continue;

                GameObject go = box.gameObject;
                if (!seenObjects.Add(go))
                    continue;

                Vector3 lossyScale = Abs(go.transform.lossyScale);
                Vector3 worldSize = Vector3.Scale(box.size, lossyScale);
                if (IsApproximatelyEqual(worldSize, _targetSize, _sizeTolerance))
                    result.Add(go);
            }
            return result;
        }

        private void ReplaceObjects(List<GameObject> matches)
        {
            if (_replacementPrefab == null || matches.Count == 0)
                return;

            bool confirmed = EditorUtility.DisplayDialog(
                "Замена примитивов префабом",
                $"Будет заменено объектов: {matches.Count}.\nОтменить операцию можно через Ctrl+Z.",
                "Заменить", "Отмена");
            if (!confirmed)
                return;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Replace Box Collider primitives with prefab");

            var touchedScenes = new HashSet<Scene>();
            int replaced = 0;
            int skippedPrefabChildren = 0;

            foreach (GameObject source in matches)
            {
                if (source == null)
                    continue;

                // Нельзя удалять отдельный дочерний объект внутри экземпляра префаба без его распаковки.
                if (PrefabUtility.IsPartOfPrefabInstance(source) &&
                    !PrefabUtility.IsOutermostPrefabInstanceRoot(source))
                {
                    skippedPrefabChildren++;
                    continue;
                }

                Scene sourceScene = source.scene;
                touchedScenes.Add(sourceScene);

                Transform sourceTransform = source.transform;
                Transform parent = sourceTransform.parent;
                int siblingIndex = sourceTransform.GetSiblingIndex();
                string sourceName = source.name;

                GameObject replacement = (GameObject)PrefabUtility.InstantiatePrefab(_replacementPrefab, sourceScene);
                Undo.RegisterCreatedObjectUndo(replacement, "Create replacement prefab");

                Transform replacementTransform = replacement.transform;
                replacementTransform.SetParent(parent, false);
                replacementTransform.SetPositionAndRotation(sourceTransform.position, sourceTransform.rotation);
                Vector3 worldBoxCenter = FindMatchingBoxCenter(source);
                replacementTransform.position = worldBoxCenter;
                replacementTransform.localScale = _copySourceLocalScale
                    ? sourceTransform.localScale
                    : replacementTransform.localScale;

                replacement.layer = source.layer;
                replacement.tag = source.tag;
                replacement.isStatic = source.isStatic;
                replacement.name = string.IsNullOrEmpty(_namePrefix)
                    ? sourceName
                    : _namePrefix + sourceName;
                replacementTransform.SetSiblingIndex(siblingIndex);

                Undo.DestroyObjectImmediate(source);
                replaced++;
            }

            foreach (Scene scene in touchedScenes)
                if (scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.MarkSceneDirty(scene);

            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.DisplayDialog(
                "Замена завершена",
                $"Заменено объектов: {replaced}" +
                (skippedPrefabChildren > 0
                    ? $"\nПропущено внутри нераспакованных префабов: {skippedPrefabChildren}."
                    : string.Empty) +
                "\n\nОтмена: Ctrl+Z.",
                "OK");
        }

        private Vector3 FindMatchingBoxCenter(GameObject go)
        {
            BoxCollider[] boxes = go.GetComponents<BoxCollider>();
            foreach (BoxCollider box in boxes)
            {
                Vector3 size = Vector3.Scale(box.size, Abs(go.transform.lossyScale));
                if (IsApproximatelyEqual(size, _targetSize, _sizeTolerance))
                    return box.bounds.center;
            }
            return go.transform.position;
        }

        private static bool IsSceneObject(GameObject go)
        {
            return go.scene.IsValid() && go.scene.isLoaded && !EditorUtility.IsPersistent(go);
        }

        private static Vector3 Abs(Vector3 value)
        {
            return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        }

        private static bool IsApproximatelyEqual(Vector3 a, Vector3 b, float tolerance)
        {
            return Mathf.Abs(a.x - b.x) <= tolerance &&
                   Mathf.Abs(a.y - b.y) <= tolerance &&
                   Mathf.Abs(a.z - b.z) <= tolerance;
        }
    }
}
