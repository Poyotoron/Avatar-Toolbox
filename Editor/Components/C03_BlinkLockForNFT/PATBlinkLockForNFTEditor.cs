using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Poyo.AvatarToolbox.BlinkLockForNFT.Editor
{
    [CustomEditor(typeof(PATBlinkLockForNFT))]
    internal sealed class PATBlinkLockForNFTEditor : UnityEditor.Editor
    {
        private static readonly GUIContent Intro = new GUIContent(
            "VRChat のアイトラッキングまたはフェイストラッキングが有効な間（UserEyeTracking または UserFaceTracking）、" +
            "FX の自動まばたきレイヤーを止めます。両方オフになるとまばたきに戻ります。");
        private static readonly GUIContent BlinkShapes = new GUIContent("まばたきブレンドシェイプ");
        private static readonly GUIContent BlinkHint = new GUIContent(
            "名前に blink を含むブレンドシェイプも自動で対象になります。");
        private static readonly GUIContent AdditionalNames = new GUIContent("追加する名前");
        private static readonly GUIContent StopLayers = new GUIContent("止めるレイヤー");
        private static readonly GUIContent Manual = new GUIContent("自分で指定する");
        private static readonly GUIContent Automatic = new GUIContent(
            "アップロード時に、FX でまばたきアニメーションを繰り返すレイヤー（FaceEmo の BLINK を含む）を自動で見つけます。");
        private static readonly GUIContent LayerNames = new GUIContent("レイヤー名");

        private readonly List<BlinkLockForNFTIssue> _issues = new List<BlinkLockForNFTIssue>();
        private readonly GUIContent _descriptorLabel = new GUIContent();
        private SerializedProperty _blinkBlendShapes;
        private SerializedProperty _manualLayers;
        private SerializedProperty _layerNames;
        private ReorderableList _blinkList;
        private ReorderableList _layerList;
        private int _blinkCount;
        private int _layerCount;
        private bool _manual;
        private bool _hasLayerNames;

        private void OnEnable()
        {
            _blinkBlendShapes = serializedObject.FindProperty("blinkBlendShapes");
            _manualLayers = serializedObject.FindProperty("manualLayers");
            _layerNames = serializedObject.FindProperty("layerNames");
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.hierarchyChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.hierarchyChanged -= Refresh;
        }

        private ReorderableList CreateList(SerializedProperty property, GUIContent title, ReorderableList previous)
        {
            var list = new ReorderableList(serializedObject, property, true, true, true, true);
            list.drawHeaderCallback = rect =>
            {
                EditorGUI.LabelField(rect, title);
            };
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                rect.height = EditorGUIUtility.singleLineHeight;
                EditorGUI.PropertyField(rect, property.GetArrayElementAtIndex(index), GUIContent.none);
            };
            list.onAddCallback = AddEmptyName;
            if (previous != null)
            {
                list.index = Mathf.Min(previous.index, property.arraySize - 1);
            }
            return list;
        }

        private static void AddEmptyName(ReorderableList list)
        {
            SerializedProperty property = list.serializedProperty;
            int index = property.arraySize++;
            property.GetArrayElementAtIndex(index).stringValue = string.Empty;
            list.index = index;
        }

        private void Refresh()
        {
            if (target == null)
            {
                return;
            }
            serializedObject.Update();
            // NOTE: コンポーネントの値を貼り付けると、行数が変わっても以前の選択行がリストに残る。
            if (_blinkList == null || _blinkCount != _blinkBlendShapes.arraySize)
            {
                _blinkList = CreateList(_blinkBlendShapes, AdditionalNames, _blinkList);
                _blinkCount = _blinkBlendShapes.arraySize;
            }
            if (_layerList == null || _layerCount != _layerNames.arraySize)
            {
                _layerList = CreateList(_layerNames, LayerNames, _layerList);
                _layerCount = _layerNames.arraySize;
            }

            var component = (PATBlinkLockForNFT)target;
            _manual = component.manualLayers;
            _hasLayerNames = BlinkLockForNFTValidator.HasLayerNames(component);
            VRCAvatarDescriptor descriptor = component.GetComponentInParent<VRCAvatarDescriptor>(true);
            string name = BlinkLockForNFTNames.FindDescriptorBlink(descriptor);
            _descriptorLabel.text = name != null ? "Descriptor から検出: " + name : "Descriptor で未設定";
            _issues.Clear();
            BlinkLockForNFTValidator.Validate(component, descriptor != null ? descriptor.transform : null, _issues);
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var component = (PATBlinkLockForNFT)target;
            if (_blinkCount != _blinkBlendShapes.arraySize || _layerCount != _layerNames.arraySize ||
                _manual != component.manualLayers || _hasLayerNames != BlinkLockForNFTValidator.HasLayerNames(component))
            {
                Refresh();
            }

            GUILayout.Label(Intro, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(BlinkShapes, EditorStyles.boldLabel);
            GUILayout.Label(_descriptorLabel, EditorStyles.miniLabel);
            GUILayout.Label(BlinkHint, EditorStyles.miniLabel);
            _blinkList.DoLayoutList();

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(StopLayers, EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_manualLayers, Manual);
            if (_manualLayers.boolValue)
            {
                _layerList.DoLayoutList();
            }
            else
            {
                GUILayout.Label(Automatic, EditorStyles.wordWrappedMiniLabel);
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                Refresh();
            }
            foreach (BlinkLockForNFTIssue issue in _issues)
            {
                EditorGUILayout.HelpBox(issue.Message, issue.IsError ? MessageType.Error : MessageType.Warning);
            }
        }
    }
}
