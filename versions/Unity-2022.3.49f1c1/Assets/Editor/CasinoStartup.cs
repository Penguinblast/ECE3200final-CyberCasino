#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class CasinoStartup {
    public const string LobbyPath="Assets/CasinoFloor/CasinoLobby.unity";
    static CasinoStartup(){EditorApplication.delayCall+=Configure;}
    public static void Configure(){
        if(EditorApplication.isCompiling||EditorApplication.isUpdating){EditorApplication.delayCall+=Configure;return;}
        var lobby=AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyPath);
        if(lobby==null){Debug.LogError("Main lobby scene not found: "+LobbyPath);return;}
        // Play always enters the actual game, even if the active editor tab is a sample scene.
        EditorSceneManager.playModeStartScene=lobby;
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(LobbyPath,true)};
        if(Application.isBatchMode||EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(SceneManager.sceneCount!=1)return;
        var current=SceneManager.GetActiveScene();
        bool untouchedEmpty=string.IsNullOrEmpty(current.path)&&!current.isDirty&&current.GetRootGameObjects().All(obj=>obj.name=="Main Camera"||obj.name=="Directional Light");
        if(untouchedEmpty)OpenLobby();
    }
    [MenuItem("Tools/CyberCasino/Open Main Lobby")]
    public static void OpenLobby(){
        if(EditorApplication.isPlayingOrWillChangePlaymode)return;
        // Explicit menu use preserves any in-progress scene work through Unity's save prompt.
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        EditorSceneManager.OpenScene(LobbyPath,OpenSceneMode.Single);
        Selection.activeObject=AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyPath);
    }
}
#endif
