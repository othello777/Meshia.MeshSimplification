#nullable enable
using CustomLocalization4EditorExtension;
using Touma.MeshSimplification;
using Touma.MeshSimplification.Editor.Localization;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
namespace Touma.MeshSimplification.Editor
{
    [CustomPropertyDrawer(typeof(MeshSimplifierOptions))]
    public class MeshSimplifierOptionsDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetDatabase.GUIDToAssetPath("457660dec4864705812a7f54de891615"));

            var root = visualTreeAsset.CloneTree();

            root.BindProperty(property);

            var languagePicker = root.Q<DropdownField>("LanguagePicker");

            var advancedFoldout = root.Q<Foldout>("AdvancedFoldout");

            var constrainOptimalPositionToggle = root.Q<Toggle>("ConstrainOptimalPositionToggle");
            var constrainOptimalPositionOptionsGroup = root.Q<GroupBox>("ConstrainOptimalPositionOptionsGroup");


            var resetOptionsButton = root.Q<Button>("ResetOptionsButton");

            LocalizationProvider.LocalizeBindedElements<MeshSimplifierOptions>(root);
            advancedFoldout.text = LocalizationProvider.Localization.Tr("Touma.MeshSimplification.MeshSimplifierOptions.Advanced");

            LocalizationProvider.Localization.MountLanguagePicker(languagePicker);

            languagePicker.RegisterValueChangedCallback(evt =>
            {
                LocalizationProvider.LocalizeBindedElements<MeshSimplifierOptions>(root);
                advancedFoldout.text = LocalizationProvider.Localization.Tr("Touma.MeshSimplification.MeshSimplifierOptions.Advanced");
            });

            constrainOptimalPositionOptionsGroup.style.display = constrainOptimalPositionToggle.value ? DisplayStyle.Flex : DisplayStyle.None;
            constrainOptimalPositionToggle.RegisterValueChangedCallback(changeEvent =>
            {
                constrainOptimalPositionOptionsGroup.style.display = changeEvent.newValue ? DisplayStyle.Flex : DisplayStyle.None;
            });



            resetOptionsButton.clicked += () =>
            {
                property.boxedValue = MeshSimplifierOptions.Default;
                property.serializedObject.ApplyModifiedProperties();
            };

            


            return root;
        }
    }

}
