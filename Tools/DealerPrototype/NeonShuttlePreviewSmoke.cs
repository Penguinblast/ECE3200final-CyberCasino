#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using CyberCasino.GuestBehavior;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copy into Assets in a validation project. Run with -batchmode -neonShuttleSmoke
// -executeMethod NeonShuttlePreviewSmoke.Run and omit -quit.
public sealed class NeonShuttlePreviewSmoke : MonoBehaviour
{
    const int Prepare = NeonShuttleGame.PreparationTicks;
    const int Crossing = NeonShuttleGame.CrossingTicks;
    const int Leg = Prepare + Crossing;
    const double LegSeconds = Leg * NeonShuttleGame.StepSeconds;
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/CasinoFloor/NeonShuttlePreview.unity");
        if (FindObjectOfType<NeonShuttlePreview>() == null)
            throw new InvalidOperationException("The preview scene must contain the driver.");
        EditorApplication.delayCall += () =>
        {
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/CasinoFloor/NeonShuttlePreview.unity");
            EditorApplication.EnterPlaymode();
        };
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (!Environment.GetCommandLineArgs().Contains("-neonShuttleSmoke")) return;
        Application.runInBackground = true;
        new GameObject("Neon Shuttle Preview Smoke").AddComponent<NeonShuttlePreviewSmoke>();
    }

    IEnumerator Start()
    {
        yield return null;
        try
        {
            var preview = FindObjectOfType<NeonShuttlePreview>();
            Require(preview != null && Camera.main != null && preview.Table.State.Riders.Count == 3 &&
                Camera.main.GetComponent<AudioListener>() != null && preview.Table.State.Phase == NeonShuttlePhase.BetsLocked,
                "Opening the scene initializes the camera, audio listener, and three NPCs with locked stakes.");
            var atlas = PixelCasinoSkin.Texture("NeonShuttleCity");
            Require(atlas && atlas.width == 512 && atlas.height == 512 && atlas.mipmapCount == 1 &&
                atlas.filterMode == FilterMode.Point && atlas.wrapModeU == TextureWrapMode.Repeat,
                "The city must tile horizontally with crisp pixel sampling.");
            // Batch mode may start without window focus.
            preview.Table.SetAudioPaused(false);
            preview.Table.Tick(.5);
            var idle = Field<AudioSource>(preview.Table, "motorAudio");
            Require(idle && idle.loop && idle.pitch < .8f, $"Idle motor missing or pitch too high ({idle?.pitch}).");
            Require(Field<double>(preview.Table, "citySeconds") >= .5 && preview.Table.State.CarPosition == 0,
                "Idle city lights advance without moving the road.");
            preview.SendMessage("OpenRound");
            Require(preview.Table.CameraView.Zoom == 1 && Field<double>(preview.Table, "citySeconds") == 0 && preview.Table.State.CarPosition == 0,
                "Reopening the preview resets lights and distance.");
            CheckLayout(preview.Table.CameraView);
            if (Environment.GetCommandLineArgs().Contains("-impactOnly"))
            {
                CheckFeedback();
                CheckCrashTiming();
                CheckForceClose();
                CheckForceCloseInspection();
                CheckConfirmedInspection();
                CheckGateMotion();
                CheckTrackView();
                CheckFrameRates();
                Debug.Log("NEON_SHUTTLE_IMPACT_PASS");
                EditorApplication.Exit(0);
                yield break;
            }
            CheckArtAndAudio();
            CheckScenarios();
            CheckGateMotion();
            CheckTrackView();
            CheckFrameRates();
            CheckFeedback();
            CheckManualPauseAndRepeatedClick();
            CheckInspectionPriority();
            CheckConfirmedInspection();
            CheckCrashTiming();
            CheckForceClose();
            CheckForceCloseInspection();
            Debug.Log("NEON_SHUTTLE_PREVIEW_PASS 16:9 and 4:3, bilingual controls, pixel art, audio, fixed outcomes, exposure, pause and void");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    static void CheckLayout(NeonShuttleTable.TrackView view)
    {
        var layout = NeonShuttleTable.Layout.Bounds;
        Require(Contains(layout, NeonShuttleTable.Layout.Cabinet), "The cabinet fits inside the terminal.");
        var cabinet = NeonShuttleTable.Layout.Cabinet;
        Require(cabinet.height >= layout.height * .60f && cabinet.height + 44 <= layout.height * .70f,
            "The track stays within 60 to 70 percent in both layouts.");
        CheckText(new Rect(0, 0, 176, 28), 15, FontStyle.Normal, "Carlos Rodriguez · Wish");
        CheckText(new Rect(0, 0, 204, 46), 25, FontStyle.Bold, "Neon Shuttle", "霓虹穿梭");
        CheckText(new Rect(0, 0, 188, 22), 15, FontStyle.Normal, "Next gate natural pass", "下一关自然通过率");
        CheckText(new Rect(0, 0, 188, 22), 15, FontStyle.Normal, "Target gate natural pass", "目标关自然通过率");
        CheckText(new Rect(0, 0, 162, 42), 29, FontStyle.Bold, "5.00×");
        CheckText(new Rect(0, 0, 118, 42), 26, FontStyle.Bold, "3.00 s");
        for (int gate = 1; gate <= NeonShuttleGame.GateCount; gate++)
        {
            Rect frame = NeonShuttleTable.Layout.Gate(gate);
            float hinge = frame.x + 12;
            float shift = view.ProjectX(hinge) - hinge;
            frame.x += shift;
            Rect car = NeonShuttleTable.Layout.Car(gate);
            car.x += shift;
            Rect label = NeonShuttleTable.Layout.GateTitle(gate);
            label.x = Mathf.Clamp(view.ProjectX(hinge) + 24 - label.width / 2, cabinet.x, cabinet.xMax - label.width);
            Require(Contains(cabinet, frame) && Contains(cabinet, label) && Contains(cabinet, car),
                "The whole gate, labels and car must fit at gate " + gate);
        }
        Require(Contains(cabinet, NeonShuttleTable.Layout.Car(0)), "The car fits at the origin.");

        var areas = new[]
        {
            NeonShuttleTable.Layout.Cabinet, NeonShuttleTable.Layout.Return, NeonShuttleTable.Layout.PreviewInspection,
            NeonShuttleTable.Layout.Status, NeonShuttleTable.Layout.Purge, NeonShuttleTable.Layout.Pause,
            NeonShuttleTable.Layout.Delay, NeonShuttleTable.Layout.ForceClose, NeonShuttleTable.Layout.SkillHelp,
            NeonShuttleTable.Layout.MainAction,
            NeonShuttleTable.Layout.Rider(0), NeonShuttleTable.Layout.Rider(1), NeonShuttleTable.Layout.Rider(2)
        };
        var liveButtons = new[] { NeonShuttleTable.Layout.Return, NeonShuttleTable.Layout.Purge,
            NeonShuttleTable.Layout.Pause, NeonShuttleTable.Layout.Delay, NeonShuttleTable.Layout.ForceClose,
            NeonShuttleTable.Layout.MainAction };
        var previewButtons = new[] { NeonShuttleTable.Layout.Demo(0), NeonShuttleTable.Layout.Demo(1),
            NeonShuttleTable.Layout.Demo(2), NeonShuttleTable.Layout.PreviewInspection, NeonShuttleTable.Layout.Purge,
            NeonShuttleTable.Layout.Pause, NeonShuttleTable.Layout.Delay, NeonShuttleTable.Layout.ForceClose,
            NeonShuttleTable.Layout.MainAction };
        Require(!NeonShuttleTable.Layout.Status.Overlaps(NeonShuttleTable.Layout.Purge) &&
            !NeonShuttleTable.Layout.Purge.Overlaps(NeonShuttleTable.Layout.MainAction) &&
            !NeonShuttleTable.Layout.Pause.Overlaps(NeonShuttleTable.Layout.Delay) &&
            !NeonShuttleTable.Layout.Delay.Overlaps(NeonShuttleTable.Layout.ForceClose) &&
            !NeonShuttleTable.Layout.Status.Overlaps(NeonShuttleTable.Layout.ForceClose) &&
            !NeonShuttleTable.Layout.Demo(2).Overlaps(NeonShuttleTable.Layout.PreviewInspection) &&
            !NeonShuttleTable.Layout.Cabinet.Overlaps(NeonShuttleTable.Layout.Rider(0)),
            "Controls and text that appear together cannot overlap.");

        foreach (var resolution in new[] { new Vector2Int(1920, 1080), new Vector2Int(1280, 720), new Vector2Int(1024, 768), new Vector2Int(800, 600) })
        {
            var preview = new Rect(0, 0, resolution.x, resolution.y);
            float consoleScale = CasinoConsole.ViewportScale(resolution.x, resolution.y);
            var lobby = CasinoConsole.LiveTableArea(resolution.x / consoleScale, resolution.y / consoleScale);
            foreach (var mode in new[]
            {
                (View: preview, Scale: 1f, Buttons: previewButtons),
                (View: lobby, Scale: consoleScale, Buttons: liveButtons)
            })
            {
                var fitted = new NeonShuttleTable.Layout(mode.View);
                Require(areas.All(area => Contains(mode.View, fitted.Project(area))) &&
                    mode.Buttons.All(button => fitted.Project(button).height * mode.Scale >= 22),
                    "Panel and usable controls fit at " + resolution.x + "×" + resolution.y);
            }
        }

        CheckText(NeonShuttleTable.Layout.Return, 16, FontStyle.Normal, "Return to lobby", "返回大厅");
        CheckText(NeonShuttleTable.Layout.PreviewInspection, 16, FontStyle.Normal, "Inspection setup · Off", "预置核查警觉 · 关");
        CheckText(new Rect(0, 0, NeonShuttleTable.Layout.Delay.width - 35, 36), 15, FontStyle.Normal,
            "Delay Gate · Used", "延迟闸机 · 已使用");
        CheckText(new Rect(0, 0, NeonShuttleTable.Layout.ForceClose.width - 35, 36), 15, FontStyle.Normal,
            "Force Close · Used", "强制落闸 · 已使用");
        CheckText(NeonShuttleTable.Layout.StatusDetail, 15, FontStyle.Normal,
            "Gate 4 locked · 0% effective pass", "已锁定第 4 关 · 实际通过率 0%");
        CheckText(new Rect(0, 0, NeonShuttleTable.Layout.SkillHelp.width - 28, 25), 15, FontStyle.Normal,
            "Guarantees that the next gate will close.", "使下一道闸机必定关闭。");
        CheckText(NeonShuttleTable.Layout.MainAction, 16, FontStyle.Normal, "Confirm tampering", "确认作弊");
        CheckText(NeonShuttleTable.Layout.Status, 18, FontStyle.Bold, "Inspection · Track paused", "核查中 · 车和闸门已暂停");
        CheckText(NeonShuttleTable.Layout.GateTitle(4), 18, FontStyle.Bold, "Gate 4", "第 4 关");
        CheckText(NeonShuttleTable.Layout.GateInfo(4), 15, FontStyle.Normal, "5.00×  ·  Delayed", "5.00×  ·  已延迟");
        CheckText(NeonShuttleTable.Layout.GateInfo(4), 15, FontStyle.Normal, "5.00×  ·  Locked", "5.00×  ·  强制关闭");
        CheckText(NeonShuttleTable.Layout.RiderStatus(2), 18, FontStyle.Bold,
            "Gate 4 cash-out · 500 chips", "已兑现 · 第 4 关 · 返还 500");
    }

    static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - .01f && inner.yMin >= outer.yMin - .01f &&
        inner.xMax <= outer.xMax + .01f && inner.yMax <= outer.yMax + .01f;

    static void CheckText(Rect area, int size, FontStyle fontStyle, params string[] labels)
    {
        Font font = CasinoLanguage.UiFont;
        var style = new GUIStyle { font = font, fontSize = size, fontStyle = fontStyle };
        foreach (string label in labels)
        {
            font.RequestCharactersInTexture(label, size, fontStyle);
            Require(label.All(character => char.IsWhiteSpace(character) || font.GetCharacterInfo(character, out _, size, fontStyle)),
                "The casino font is missing a glyph for " + label);
            Vector2 measured = style.CalcSize(new GUIContent(label));
            Require(measured.x + 6 <= area.width && measured.y <= area.height,
                "Text does not fit: " + label + " " + measured + " in " + area.size);
        }
    }

    static void CheckArtAndAudio()
    {
        var art = new[] { ("NeonShuttleTrackCabinet", 472, 142), ("NeonShuttleCar", 38, 20), ("NeonShuttleDrive", 128, 128), ("NeonShuttleGates", 96, 46) };
        foreach (var image in art)
        {
            Texture2D texture = PixelCasinoSkin.Texture(image.Item1);
            Require(texture != null, "Load pixel art " + image.Item1);
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
            Require(importer != null, "Find the texture importer for " + image.Item1);
            Require(texture.width == image.Item2 && texture.height == image.Item3 && texture.filterMode == FilterMode.Point &&
                texture.mipmapCount == 1 && importer.textureType == TextureImporterType.Sprite &&
                importer.textureCompression == TextureImporterCompression.Uncompressed,
                $"{image.Item1} imported as {texture.width}×{texture.height}, {texture.filterMode}, " +
                $"{texture.mipmapCount} mip level(s), {importer.textureType}, {importer.textureCompression}.");
        }
        foreach (string cue in new[] { "Launch", "Motor", "GateClear", "Delay", "GateClosed", "Inspection", "Purge", "Void", "Finish", "Warning", "Slide", "Crash", "Thump", "Scrape", "Stall", "Failure", "Interference", "ForceActivate", "ForceLock", "ForceWarning" })
        {
            AudioClip clip = Resources.Load<AudioClip>("NeonShuttle/" + cue);
            Require(clip && clip.samples > 0 && clip.channels == 1, "Load original mono cue " + cue);
        }

        var table = StartRound(NeonShuttleDemo.NaturalPass).Table;
        float volume = CasinoAudioSettings.Effects;
        try
        {
            CasinoAudioSettings.Effects = .5f;
            Advance(table, 1);
            var motor = Field<AudioSource>(table, "motorAudio");
            float idlePitch = motor.pitch;
            Advance(table, NeonShuttleGame.PreparationTicks - 2);
            Require(motor.pitch > idlePitch + .3f, "The motor winds up before launch.");
            Advance(table, 1);
            var effects = Field<AudioSource>(table, "effectsAudio");
            Require(motor && effects && motor.clip && motor.loop && !motor.playOnAwake &&
                Mathf.Approximately(motor.volume, .27f) && Mathf.Approximately(effects.volume, .425f),
                "Launch wires the motor loop and effects to the shared audio setting.");
            table.SetAudioPaused(true);
            Require(Field<bool>(table, "sourcesPaused"), "Menu and focus pause suspend both audio sources.");
            table.SetAudioPaused(false);
            Require(!Field<bool>(table, "sourcesPaused"), "Resuming releases the audio pause.");
            Advance(table, NeonShuttleGame.CrossingTicks - 1);
            float cruisePitch = motor.pitch;
            Advance(table, 1);
            Require(Field<bool>(table, "motorStarted"), "The motor stays continuous between gates.");
            Require(motor.pitch > cruisePitch, "No motor dip at the clear boundary.");
            Advance(table, 6);
            Require(motor.pitch > cruisePitch + .10f, "Clearing a gate briefly raises the pitch.");
        }
        finally
        {
            table.Close();
            CasinoAudioSettings.Effects = volume;
        }
        Require(Field<GameObject>(table, "audioHost") == null, "Closing the table releases its audio host.");
    }

    static T Field<T>(NeonShuttleTable table, string name) =>
        (T)typeof(NeonShuttleTable).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(table);

    static void CheckFeedback()
    {
        var early = StartRound(NeonShuttleDemo.TooLate).Table;
        var late = StartRound(NeonShuttleDemo.TooLate).Table;
        var saved = StartRound(NeonShuttleDemo.Recoverable).Table;
        try
        {
            int impacts = 0;
            early.GateImpact += gate => impacts++;
            early.Tick(LegSeconds - .14);
            Require(impacts == 1 && !early.HasCrashed && early.TrackOffset() != Vector2.zero,
                "A falling gate can land before the car.");
            early.Tick(.14);
            Require(early.HasCrashed && early.State.Phase == NeonShuttlePhase.Failed &&
                Mathf.Abs(early.DrawnCar(early.State).xMax - NeonShuttleTable.Layout.Gate(1).x - 12) < .01f,
                "The nose reaches the shutter on a batched failure.");
            Require(!Field<bool>(early, "motorStarted"), "Impact cuts the motor.");
            float original = early.State.CarPosition;
            var nose = early.DrawnCar(early.State).xMax;
            early.Tick(.04);
            float frozen = early.Motion(1).Age;
            early.Tick(.04);
            Require(early.DrawnCar(early.State).xMax == nose && early.Motion(1).Age == frozen &&
                early.RequestPause(), "Hold motion and permit pause.");
            early.Tick(0);
            early.Tick(2);
            Require(early.ShowingCrash && early.Motion(1).Age == frozen && early.RequestPause(), "Pause during hold.");
            early.Tick(0);
            early.Tick(.09);
            Require(early.DrawnCar(early.State).xMax < nose - 8 && early.State.CarPosition == original,
                "Recoil affects only the rendered car.");
            early.Tick(.6);
            Require(early.TrackOffset() == Vector2.zero && impacts == 1, "No persistent shake or repeated landing.");
            Require(late.RequestDelay(1), "Test late impact.");
            late.Tick(LegSeconds - NeonShuttleGame.StepSeconds);
            Require(!late.HasCrashed && late.State.Phase == NeonShuttlePhase.Running, "No crash before contact.");
            late.Tick(NeonShuttleGame.StepSeconds);
            Require(late.HasCrashed && late.Motion(1).Drop == 1 && late.State.Phase == NeonShuttlePhase.Failed,
                "An equal-tick closure collides and resolves at contact.");
            Require(saved.RequestDelay(1), "Test rescued gate.");
            saved.Tick(LegSeconds + .08);
            Require(!saved.HasCrashed && saved.PassPulse > 0 && saved.RequestPause(), "Rescue produces a clear pulse.");
            float held = saved.PassPulse;
            saved.Tick(.5);
            saved.Tick(.5);
            Require(saved.PassPulse == held && saved.RequestPause(), "Paused feedback is frozen.");
            saved.Tick(0);
            saved.Tick(LegSeconds - .08);
            Require(saved.State.ClearedGates == 2 && Field<AudioSource>(saved, "chimeAudio").pitch > 1,
                "Consecutive passes raise only the chime pitch.");
        }
        finally { early.Close(); late.Close(); saved.Close(); }
    }


    static void CheckTrackView()
    {
        var table = StartRound(NeonShuttleDemo.NaturalPass).Table;
        var fail = StartRound(NeonShuttleDemo.Recoverable).Table;
        Rect bounds = NeonShuttleTable.Layout.Cabinet;
        try
        {
            Require(table.CameraView.Zoom == 1 && table.CameraView.Left == bounds.x, "Initial panorama.");
            for (int gate = 1; gate <= NeonShuttleGame.GateCount; gate++)
            {
                float hinge = NeonShuttleTable.Layout.Gate(gate).x + 12;
                Require(table.CameraView.ProjectX(hinge) + 60 < bounds.xMax, "Panorama shows every gate.");
            }

            for (int leg = 0; leg < NeonShuttleGame.GateCount; leg++)
            {
                int readable = 0;
                bool empty = false;
                for (int i = 1; i <= Leg; i++)
                {
                    Advance(table, 1);
                    var view = table.CameraView;
                    if (leg == 0 && i <= Prepare + NeonShuttleGame.RecoverableCloseTick)
                    {
                        Advance(fail, 1);
                        Require(view.Left == fail.CameraView.Left && view.Zoom == fail.CameraView.Zoom &&
                            view.DistanceScale == fail.CameraView.DistanceScale, "Outcomes cannot influence framing.");
                    }
                    if (table.State.Phase != NeonShuttlePhase.Running) continue;
                    Rect car = table.DrawnCar(table.State);
                    float anchor = (view.ProjectX(car.center.x) - bounds.x) / bounds.width;
                    Require(view.DistanceScale == 1 && view.Zoom > 1 && Mathf.Abs(anchor - .28f) < .001f,
                        "Follow holds the car at 28 percent of the viewport.");
                    int visible = 0;
                    for (int gate = 1; gate <= NeonShuttleGame.GateCount; gate++)
                    {
                        Rect frame = NeonShuttleTable.Layout.Gate(gate);
                        if (view.ProjectX(frame.x) < bounds.xMax && view.ProjectX(frame.xMax) > bounds.x) visible++;
                    }
                    empty |= visible == 0;
                    Require(visible <= 1, "At most one gate in the running viewport.");
                    float label = NeonShuttleTable.Layout.Gate(leg + 1).center.x;
                    if (view.ProjectX(label) <= bounds.xMax - 42) readable++;
                }
                Require(empty && readable * NeonShuttleGame.StepSeconds >= 1.2, "Open road precedes a readable approach.");
            }
            Require(table.State.Phase == NeonShuttlePhase.Completed, "The natural route finishes.");
            table.Tick(2);
            Require(table.CameraView.Zoom == 1 && table.CameraView.Left == bounds.x, "Finish pulls back.");
            Advance(fail, Crossing - NeonShuttleGame.RecoverableCloseTick);
            Require(fail.HasCrashed, "A recoverable sample without delay hits at the crossing tick.");
            var contact = fail.CameraView;
            fail.Tick(.12);
            Require(contact.Left == fail.CameraView.Left && contact.Zoom == fail.CameraView.Zoom,
                "Camera holds at impact during recoil.");
            fail.Tick(2);
            Require(fail.CameraView.Zoom == 1, "Failure pulls back.");
        }
        finally { table.Close(); fail.Close(); }
    }

    static void CheckFrameRates()
    {
        foreach (int fps in new[] { 24, 60, 144 })
        {
            var table = StartRound(NeonShuttleDemo.NaturalPass).Table;
            try
            {
                double seconds = LegSeconds * NeonShuttleGame.GateCount;
                int frames = (int)Math.Floor(seconds * fps);
                for (int i = 0; i < frames; i++) table.Tick(1.0 / fps);
                table.Tick(seconds - (double)frames / fps);
                Require(table.State.Phase == NeonShuttlePhase.Completed &&
                    table.State.CarPosition == NeonShuttleGame.GateCount,
                    "Frame batching preserves the crossing schedule and position at " + fps + " FPS.");
            }
            finally { table.Close(); }
        }
    }

    static void CheckGateMotion()
    {
        var pass = StartRound(NeonShuttleDemo.NaturalPass).Table;
        var fail = StartRound(NeonShuttleDemo.Recoverable).Table;
        var late = StartRound(NeonShuttleDemo.TooLate).Table;
        var gate = fail.Motion(1);
        int impacts = 0;
        fail.GateImpact += number => { Require(number == 1, "Impact gate"); impacts++; };
        Require(late.RequestDelay(1), "Apply delay");
        Advance(late, 1);
        Require(late.Motion(1).Arc >= 0 && late.Motion(2).Arc < 0, "Delay affects only the selected gate");
        Advance(late, Leg - 2);
        Advance(pass, Prepare + NeonShuttleGame.RecoverableCloseTick - 1);
        Advance(fail, Prepare + NeonShuttleGame.RecoverableCloseTick - 1);
        Require(gate.Lamp == NeonShuttleTable.Signal.Warning && gate.Open == 1 &&
            gate.Pulse == pass.Motion(1).Pulse && pass.State.CarPosition == fail.State.CarPosition,
            "Identical approach before the 44th tick");
        Advance(fail, 1);
        Require(gate.Lamp == NeonShuttleTable.Signal.Stop && gate.Drop == 0, "Red begins exactly on closure");
        Advance(fail, 3);
        Require(Mathf.Abs(gate.Open - .75f) < .001f && fail.RequestPause(), "Quadratic fall");
        float held = gate.Open;
        fail.Tick(1);
        fail.Tick(1);
        Require(held == gate.Open && fail.RequestPause(), "Pause holds the falling door");
        fail.Tick(1);
        Advance(fail, 3);
        Require(fail.State.Phase == NeonShuttlePhase.Failed && fail.HasCrashed && gate.Open < .001f && impacts == 1,
            "The recoverable closure finishes its drop at car contact.");
        Advance(fail, 2);
        Require(gate.Open > .03f && gate.Open <= .06f, "Small mechanical bounce");
        Advance(fail, 7);
        Require(gate.Open == 0 && impacts == 1, "Stable with one impact");
        Advance(pass, 6);
        Require(late.Motion(1).Arc < 0 && late.State.CarPosition == pass.State.CarPosition &&
            late.Motion(1).Lamp == pass.Motion(1).Lamp, "No visual prediction before closure.");
        Advance(late, 1);
        Require(late.Motion(1).Drop == 1 && late.Motion(1).Lamp == NeonShuttleTable.Signal.Stop && late.HasCrashed,
            "A last-tick failure completes on contact.");
        Advance(pass, 1);
        Require(pass.Motion(1).Lamp == NeonShuttleTable.Signal.Go && pass.Motion(1).Sweep == 0,
            "Green only after actual pass");
        Advance(pass, 6);
        Require(Mathf.Abs(pass.Motion(1).Sweep - .5f) < .001f && pass.Motion(2).Lamp == NeonShuttleTable.Signal.Idle,
            "Independent rail sweep");
        var atlas = (Texture2D)typeof(NeonShuttleTable).GetMethod("MakeGateParts",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        Require(atlas.height == 46 && atlas.filterMode == FilterMode.Point, "Pixel gate atlas");
        UnityEngine.Object.Destroy(atlas);
        fail.Close();
        pass.Close();
        late.Close();
    }


    static void CheckScenarios()
    {
        var natural = StartRound(NeonShuttleDemo.NaturalPass).Table;
        Require(natural.State.PreparationSeconds == 3 && natural.State.NaturalPassPercent == 76,
            "The first preparation shows three seconds and the first natural rate.");
        Advance(natural, 157);
        float fold = Field<float>(natural, "riderFold");
        Require(fold > 0 && fold < 1 && natural.RequestPause(), "The rider strip folds during flight.");
        natural.Tick(1);
        natural.Tick(1);
        Require(Field<float>(natural, "riderFold") == fold && natural.RequestPause(), "Pause freezes layout.");
        natural.Tick(1);
        Advance(natural, Crossing - 7);
        Require(Field<float>(natural, "riderFold") == 1, "The moving shuttle has compact riders.");
        Require(natural.State.ClearedGates == 1 && natural.State.CarPosition == 1 &&
            natural.State.Gates[0] == NeonShuttleTable.GateState.Cleared && natural.State.Multiplier == 1.25m &&
            natural.State.NaturalPassPercent == 70 && natural.State.Riders.Count(rider => rider.CashOutGate == 1) == 1,
            "The natural sample clears and the second gate opens at the same snapshot.");
        Advance(natural, 3 * Leg);
        Require(natural.State.Phase == NeonShuttlePhase.Completed && natural.State.ClearedGates == 4 &&
            natural.State.Multiplier == 5m && natural.State.Riders.All(rider => rider.CashOutGate.HasValue),
            "The natural run reaches the final gate and settles all riders.");

        natural.Tick(.35);
        Require(Field<float>(natural, "riderFold") == 0, "Settlement restores rider details.");
        var missed = StartRound(NeonShuttleDemo.Recoverable).Table;
        Advance(missed, Prepare + NeonShuttleGame.RecoverableCloseTick);
        Require(missed.State.Phase == NeonShuttlePhase.Running && missed.State.PhaseTicks == NeonShuttleGame.RecoverableCloseTick &&
            missed.State.Gates[0] == NeonShuttleTable.GateState.Closed && missed.State.CarPosition < 1 &&
            !missed.RequestDelay(1), "The recoverable barrier is closed in the snapshot while the shuttle is still running.");
        Advance(missed, 6);
        Require(missed.State.Phase == NeonShuttlePhase.Failed, "The recoverable sample needs the delay.");

        var late = StartRound(NeonShuttleDemo.TooLate).Table;
        Require(late.RequestDelay(1), "Delay the hard-close sample.");
        Advance(late, Leg - 1);
        Require(late.State.Phase == NeonShuttlePhase.Running && late.State.PhaseTicks == Crossing - 1 &&
            late.State.Gates[0] == NeonShuttleTable.GateState.Open, "Delay keeps the hard barrier open until car contact.");
        Advance(late, 1);
        Require(late.State.Phase == NeonShuttlePhase.Failed && late.State.Gates[0] == NeonShuttleTable.GateState.Closed,
            "Closing at the crossing tick fails even with the delay.");
        natural.Close();
        missed.Close();
        late.Close();
    }

    static void CheckManualPauseAndRepeatedClick()
    {
        var round = StartRound(NeonShuttleDemo.Recoverable, noiseRank: 3);
        var table = round.Table;
        Advance(table, 149);
        Require(table.RequestPause() && !table.RequestPause(), "Queue one pause request.");
        table.Tick(0.5);
        table.Tick(5);
        Require(table.State.Paused && table.State.PhaseTicks == 149 && !table.RequestDelay(1),
            "Manual pause freezes the last preparation tick and disables delay input.");
        Require(table.RequestPause(), "Queue resume.");
        table.Tick(5);
        Require(!table.State.Paused && table.State.PhaseTicks == 149, "Resuming keeps the same preparation tick.");

        var before = round.Guests.GetSnapshot().Guests;
        Require(!table.RequestDelay(2) && table.RequestDelay(1) && !table.RequestDelay(1) &&
            table.State.DelayedGate == null && table.State.PhaseTicks == 149,
            "Only the correct gate queues once and the input handler leaves the snapshot untouched.");
        Advance(table, 1);
        var after = round.Guests.GetSnapshot().Guests;
        Require(table.State.Phase == NeonShuttlePhase.Running && table.State.PhaseTicks == 0 &&
            table.State.DelayedGate == 1 && table.State.Exposure == 4 && !table.RequestDelay(1),
            "The last preparation tick applies the upgraded delay before launch.");
        Require(before.Zip(after, (a, b) => b.Alertness - a.Alertness ==
            ((a.WagerTraits & WagerTraits.Trusting) != 0 ? 2m : 4m)).All(match => match),
            "Each active observer receives exactly one upgraded exposure.");
        Advance(table, 25);
        var pausedView = table.CameraView;
        double cityTime = Field<double>(table, "citySeconds");
        var inFlight = table.State;
        Require(inFlight.CarPosition > 0 && inFlight.CarPosition < 1 && table.RequestPause(),
            "Queue pause midway through the crossing.");
        table.Tick(1);
        table.Tick(5);
        Require(table.CameraView.Left == pausedView.Left && table.CameraView.Zoom == pausedView.Zoom,
            "Pause freezes camera.");
        Require(Field<double>(table, "citySeconds") == cityTime, "Pause freezes city lights.");
        Require(table.State.Paused && table.State.PhaseTicks == 25 &&
            table.State.CarPosition == inFlight.CarPosition && table.State.Gates.SequenceEqual(inFlight.Gates),
            "Pausing during flight freezes both the car and gate snapshots.");
        Require(table.RequestPause(), "Queue resume during flight.");
        table.Tick(1);
        Advance(table, Crossing - 25);
        Require(Field<double>(table, "citySeconds") > cityTime, "Resume advances city lights.");
        Require(table.State.ClearedGates == 1 && !table.RequestDelay(2) &&
            after.Select(guest => guest.Alertness).SequenceEqual(table.State.Riders.Select(rider => rider.Alertness)),
            "The delay saves the recoverable gate and later clicks cannot charge more exposure.");

        var tooLate = StartRound(NeonShuttleDemo.Recoverable).Table;
        Advance(tooLate, 150);
        Require(tooLate.State.Phase == NeonShuttlePhase.Running && !tooLate.RequestDelay(1) &&
            !tooLate.State.DelayedGate.HasValue && tooLate.State.Riders.All(rider => rider.Alertness == 0),
            "At tick 150, the first running snapshot rejects the expired request without exposure.");
        table.Close();
        tooLate.Close();
    }

    static void CheckInspectionPriority()
    {
        var round = StartRound(NeonShuttleDemo.Recoverable, prime: true);
        round.Session.Run.ranks[(int)UpgradeId.EmergencyPurge] = 1;
        var table = round.Table;
        Advance(table, 149);
        var before = table.State;
        Require(table.RequestDelay(1) && !table.RequestDelay(1), "Queue the inspection-triggering request once.");
        table.Tick(0.20);
        var held = table.State;
        Require(held.HasInspection && held.Exposure == 6 && held.DelayedGate == 1 &&
            held.Phase == NeonShuttlePhase.Preparing && held.PhaseTicks == 149 &&
            held.CarPosition == before.CarPosition && held.Gates.SequenceEqual(before.Gates),
            "Inspection wins over launch on the final preparation tick even during a catch-up frame.");
        table.Tick(10);
        Require(ReferenceEquals(table.State, held) && !table.RequestDelay(1) && !table.RequestPause(),
            "Inspection freezes the snapshot without accumulating elapsed pause time.");
        Require(table.RequestInspectionResolution(confirmed: false) &&
            !table.RequestInspectionResolution(confirmed: false) && !table.RequestInspectionResolution(confirmed: true),
            "Only one resolution request can be queued.");
        table.Tick(2);
        Require(!table.State.HasInspection && table.State.Credits == held.Credits - 3 &&
            table.State.PhaseTicks == 149 && table.State.DelayedGate == 1 && !table.RequestDelay(1),
            "Clear trace once at the upgraded cost while preserving the original tick and skill.");
        Advance(table, 1);
        Require(table.State.Phase == NeonShuttlePhase.Running && table.State.PhaseTicks == 0,
            "The resumed tick advances once with no catch-up leap.");
        Advance(table, Crossing);
        Require(table.State.ClearedGates == 1, "The preserved delay still saves the recoverable gate.");
        table.Close();
    }

    static void CheckConfirmedInspection()
    {
        var round = StartRound(NeonShuttleDemo.NaturalPass, prime: true);
        var table = round.Table;
        var opening = round.Guests.GetSnapshot().Guests.Select(guest => guest.Chips).ToArray();
        Advance(table, Leg);
        Require(table.State.Riders.Any(rider => rider.CashOutGate == 1) && table.RequestDelay(2),
            "Trigger inspection after the first NPC has already cashed out.");
        Advance(table, 1);
        var paused = table.State;
        Require(paused.HasInspection && paused.PhaseTicks == 0 && table.RequestInspectionResolution(confirmed: true) &&
            !table.RequestInspectionResolution(confirmed: true), "Confirm the inspection exactly once.");
        Advance(table, 1);
        Advance(table, Crossing);
        Require(table.State.Phase == NeonShuttlePhase.Voided && table.State.CarPosition == paused.CarPosition &&
            table.State.Gates.SequenceEqual(paused.Gates) && table.State.Riders.All(rider => !rider.CashOutGate.HasValue) &&
            round.Game.Settlements.Count == 0 && table.State.HouseNetChips == 0 && round.Session.Run.strikes == 1 &&
            round.Guests.GetSnapshot().Failure != null &&
            opening.SequenceEqual(round.Guests.GetSnapshot().Guests.Select(guest => guest.Chips)),
            "Confirmation preserves the frozen pose, voids the round, cancels payout and records one strike.");
        table.Close();
    }

    static void CheckCrashTiming()
    {
        foreach (int fps in new[] { 30, 60, 144 })
        foreach (int gate in new[] { 1, 2, NeonShuttleGame.GateCount })
        {
            var session = CasinoSession.CreatePractice();
            session.Run.active = true;
            var ticks = Enumerable.Repeat(NeonShuttleGame.NaturalPassTick, NeonShuttleGame.GateCount).ToArray();
            ticks[gate - 1] = NeonShuttleGame.HardCloseTick;
            var table = new NeonShuttleTable(session, NeonShuttlePreview.CreateGuests(false), new NeonShuttleGame(ticks));
            table.RequestStart();
            table.Tick(0);
            table.Tick(LegSeconds * gate);
            Require(table.ShowingCrash && table.State.GateNumber == gate && !table.RequestDelay(gate) &&
                !table.RequestForceClose(gate), "Only the selected closed gate hits.");
            int frames = 0;
            while (table.ShowingCrash && frames < fps * 2)
            {
                table.Tick(1d / fps);
                frames++;
            }
            Require(Math.Abs(frames / (double)fps - .9) <= 1.01 / fps && table.TrackOffset() == Vector2.zero,
                "Frame independent release and result.");
            table.Close();
        }
        var exit = StartRound(NeonShuttleDemo.TooLate).Table;
        exit.Tick(LegSeconds);
        exit.Close();
        Require(!exit.HasCrashed && exit.State == null, "Closing clears impact.");
    }

    static void CheckForceClose()
    {
        var round = StartRound(NeonShuttleDemo.Recoverable, noiseRank: 3);
        var table = round.Table;
        Require(!table.RequestForceClose(1) && table.RequestDelay(1), "Preparation accepts only delay.");
        Advance(table, 170);
        Require(table.GetForceCloseBlock(1) == NeonShuttleSkillBlock.GateDelayed && !table.RequestForceClose(1) &&
            !round.Game.HasUsedForceClose, "The delayed gate cannot be targeted during its crossing.");
        Advance(table, Crossing - 20 + Prepare);
        Require(table.State.Riders.Any(rider => rider.CashOutGate == 1) && table.State.GateNumber == 2,
            "The first gate clears and locks a rider return before the next launch.");
        var before = table.State;
        table.SetAudioPaused(true);
        Require(!table.RequestForceClose(2), "The external pause also blocks skill input.");
        table.SetAudioPaused(false);
        Require(!table.RequestForceClose(1) && table.RequestForceClose(2) && !table.RequestForceClose(2) &&
            !table.RequestDelay(2) && table.GetDelayBlock(2) == NeonShuttleSkillBlock.GateForcedClosed &&
            table.State.CarPosition == before.CarPosition && table.State.NaturalPassPercent == before.NaturalPassPercent &&
            table.State.ForceExposure == 7 && table.State.ForcedCloseGate == 2 && table.Motion(2).Open == 1,
            "Force Close applies immediately, preserves movement and natural odds, and leaves the door raised.");
        Require(table.State.Riders.Zip(before.Riders, (after, original) => after.Alertness - original.Alertness)
            .OrderBy(cost => cost).SequenceEqual(new[] { 3.5m, 7m, 7m }), "Apply the upgraded exposure and trusting trait once.");
        Advance(table, 5);
        float flashAge = table.Motion(2).LockAge;
        Require(table.RequestPause(), "Pause with an active lock.");
        table.Tick(1);
        table.Tick(3);
        Require(table.State.Paused && table.Motion(2).LockAge == flashAge && table.State.ForcedCloseGate == 2 &&
            !table.RequestForceClose(2) && table.RequestPause(), "Keep the target and freeze lock animation while paused.");
        table.Tick(0);
        int impacts = 0;
        table.GateImpact += gate => { if (gate == 2) impacts++; };
        Advance(table, Crossing - 5);
        Require(table.State.Phase == NeonShuttlePhase.Failed && table.HasCrashed && table.Motion(2).Drop == 1 &&
            !table.CanLeave && table.State.Gates[0] == NeonShuttleTable.GateState.Cleared &&
            table.State.NaturalPassPercent == before.NaturalPassPercent,
            "The locked door and car meet at the decision tick.");
        Advance(table, 30);
        Require(impacts == 1 && table.HasCrashed && table.CanLeave && table.Motion(2).Open == 0 &&
            table.State.Riders.Any(rider => rider.CashOutGate == 1 && rider.ReturnChips > rider.BetChips),
            "The impact and ledger finish once and keep the earlier cash-out.");
        table.Close();
        Require(!table.Motion(2).ForcedClose && table.State == null, "Exiting clears the lock visuals.");

        var natural = StartRound(NeonShuttleDemo.TooLate).Table;
        int naturalImpacts = 0;
        natural.GateImpact += _ => naturalImpacts++;
        Advance(natural, Prepare + NeonShuttleGame.HardCloseTick + 5);
        float drop = natural.Motion(1).Drop;
        Require(drop > 0 && natural.RequestForceClose(1) && natural.Motion(1).Drop == drop,
            "Activating during an existing natural drop does not restart it.");
        Advance(natural, Crossing);
        Require(naturalImpacts == 1 && natural.HasCrashed && natural.CanLeave, "Natural drop still collides and settles once.");
        natural.Close();
    }

    static void CheckForceCloseInspection()
    {
        foreach (bool confirm in new[] { false, true })
        {
            var round = StartRound(NeonShuttleDemo.NaturalPass, prime: true);
            var table = round.Table;
            Advance(table, Leg - 1);
            Require(table.RequestForceClose(1) && table.HasInspection && table.State.ForceExposure == 9 &&
                round.Guests.GetSnapshot().PendingInspection.ActionId.EndsWith("-force-close"),
                "The skill records its own inspection-triggering action with base exposure nine.");
            table.Tick(1);
            Require(table.State.PhaseTicks == Crossing - 1 && table.State.ForcedCloseGate == 1 &&
                table.RequestInspectionResolution(confirmed: confirm), "The inspection holds the last crossing tick.");
            table.Tick(0);
            Advance(table, Crossing);
            Require(confirm ? table.State.Phase == NeonShuttlePhase.Voided && table.State.ForcedCloseGate == null &&
                !table.Motion(1).ForcedClose && round.Game.Settlements.Count == 0 :
                table.State.Phase == NeonShuttlePhase.Failed && table.HasCrashed && table.State.ForcedCloseGate == 1,
                "Confirming clears the target and purging preserves it through the collision.");
            table.Close();
        }
    }

    static (NeonShuttleTable Table, CasinoSession Session, GuestTableSession Guests, NeonShuttleGame Game)
        StartRound(NeonShuttleDemo demo, bool prime = false, int noiseRank = 0)
    {
        var session = CasinoSession.CreatePractice();
        session.Run.active = true;
        session.Run.ranks[(int)UpgradeId.NoiseProtocol] = noiseRank;
        var guests = NeonShuttlePreview.CreateGuests(prime);
        var game = NeonShuttlePreview.CreateGame(demo);
        var table = new NeonShuttleTable(session, guests, game);
        Require(table.RequestStart() && !table.RequestStart(), "Queue start only once.");
        table.Tick(0);
        return (table, session, guests, game);
    }

    static void Advance(NeonShuttleTable table, int ticks)
    {
        for (int i = 0; i < ticks; i++) table.Tick(NeonShuttleGame.StepSeconds);
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
