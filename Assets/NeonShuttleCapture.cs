#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class NeonShuttleCapture : MonoBehaviour
{
    static string Output => Path.Combine(Directory.GetCurrentDirectory(), "../docs", "NeonShuttleCaptures");

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/CasinoFloor/NeonShuttlePreview.unity");
        // Wait for the normal editor layout to finish loading before opening Game View.
        double ready = EditorApplication.timeSinceStartup + 3;
        EditorApplication.update += StartCapture;
        void StartCapture()
        {
            if (EditorApplication.timeSinceStartup < ready || EditorApplication.isCompiling) return;
            EditorApplication.update -= StartCapture;
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/CasinoFloor/NeonShuttlePreview.unity");
            EditorApplication.EnterPlaymode();
        }
    }

    [RuntimeInitializeOnLoadMethod]
    static void Begin()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-neonShuttleCapture") >= 0)
            new GameObject("Capture runner").AddComponent<NeonShuttleCapture>();
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        var preview = FindObjectOfType<NeonShuttlePreview>();
        preview.enabled = false;
        gameObject.AddComponent<NeonShuttleCaptureOverlay>().Preview = preview;
        Directory.CreateDirectory(Output);
        yield return Capture("01-overview");
        preview.Table.RequestStart();
        preview.Table.Tick(0);
        preview.Table.Tick(2.5);
        yield return Capture("02-launch");
        preview.Table.Tick(1.3);
        yield return Capture("03-cruise");
        preview.Table.Tick(1.6);
        yield return Capture("04-approach");
        preview.ResetForCapture(NeonShuttleDemo.TooLate);
        preview.Table.RequestStart();
        preview.Table.Tick(0);
        preview.Table.Tick((NeonShuttleGame.PreparationTicks + NeonShuttleGame.CrossingTicks) *
            NeonShuttleGame.StepSeconds - .10);
        for (int frame = 0; frame <= 66; frame++)
        {
            if (frame > 0) preview.Table.Tick(1d / 60);
            if (frame == 6 && !preview.Table.HasCrashed) throw new System.Exception("Missing impact");
            yield return Capture("impact-" + frame.ToString("D3"));
        }
        Debug.Log("NEON_SHUTTLE_CAPTURES_DONE");
        EditorApplication.Exit(0);
    }

    static IEnumerator Capture(string name)
    {
        yield return null;
        yield return new WaitForEndOfFrame();
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), texture.EncodeToPNG());
        Destroy(texture);
    }
}

public sealed class NeonShuttleCaptureOverlay : MonoBehaviour
{
    public NeonShuttlePreview Preview;
    void OnGUI() => Preview.SendMessage("OnGUI");
}
#endif
