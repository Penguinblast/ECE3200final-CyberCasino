#if UNITY_EDITOR
using UnityEditor;using UnityEngine;using UnityEngine.Rendering.Universal;
[InitializeOnLoad] public static class DiceRendererSetup {
 static DiceRendererSetup(){EditorApplication.delayCall+=Ensure;}
 public static void Ensure(){var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/UniversalRP.asset");if(!pipeline)return;
 const string path="Assets/Settings/DiceForwardRenderer.asset";var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);if(!renderer){renderer=ScriptableObject.CreateInstance<UniversalRendererData>();renderer.name="DiceForwardRenderer";AssetDatabase.CreateAsset(renderer,path);}
 var serialized=new SerializedObject(pipeline);var list=serialized.FindProperty("m_RendererDataList");for(int i=0;i<list.arraySize;i++)if(list.GetArrayElementAtIndex(i).objectReferenceValue==renderer)return;int index=list.arraySize;list.InsertArrayElementAtIndex(index);list.GetArrayElementAtIndex(index).objectReferenceValue=renderer;serialized.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssets();
 }
}
#endif
