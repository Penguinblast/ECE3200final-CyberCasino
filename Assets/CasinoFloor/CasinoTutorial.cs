using UnityEngine;

internal static class CasinoTutorial
{
    internal const string Table = "table.baccarat";

    internal static string Target(int stage, string zone)
    {
        if (stage == CasinoSession.TutorialTable && zone == "lobby") return Table;
        if (stage == CasinoSession.TutorialContacts && zone == "office") return "device.computer";
        if (stage == CasinoSession.TutorialContacts && zone == "restroom") return "device.mirror";
        return null;
    }

    internal static void Draw(CasinoSession session, string zone, string panel, string table, string baccaratHint, bool claimed)
    {
        if (session.TutorialStage == 0) return;
        bool zh = CasinoLanguage.Chinese;
        string hint;
        if (session.Run.HasOffer)
            hint = zh ? "比较三张强化卡的数值，选一张带入下一局。" : "Compare the three upgrades and pick one for your next round.";
        else if (claimed)
            hint = zh ? "选择下一张赌桌，回到大厅。" : "Choose the next table to return to the lobby.";
        else if (session.TutorialStage == CasinoSession.TutorialContacts)
            hint = zone == "office" ? (zh ? "点击经理电脑，查看合约奖励。" : "Connect to the manager's computer to see available contracts.")
                : zone == "restroom" ? (zh ? "点击镜子，查看赌客的愿望。" : "Connect to the mirror to meet the guest.")
                : (zh ? "去右侧经理房接合约，或去左侧厕所接愿望。" : "Visit the manager on the right for a contract, or the restroom on the left for a wish.");
        else if (table == Table)
            hint = baccaratHint;
        else if (panel.Length == 0 && zone == "lobby")
            hint = zh ? "点击大厅左下方高亮的百家乐桌，连接第一局。" : "Connect to the highlighted Baccarat table in the lower left of the hall.";
        else hint = zh ? "首局引导在百家乐桌。回到大厅后点击高亮的赌桌。" : "The introduction is at Baccarat. Return to the lobby and connect to the highlighted table.";

        float s = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
        var previous = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        try
        {
            float w = Screen.width / s, y = Screen.height / s - 46;
            CasinoFeedOverlay.Fill(new Rect(0, y, w, 46), new Color32(13, 31, 40, 255));
            CasinoFeedOverlay.Fill(new Rect(0, y, 5, 46), new Color32(93, 226, 194, 255));
            var label = new GUIStyle(GUI.skin.label) { font = CasinoLanguage.UiFont, fontSize = 17,
                alignment = TextAnchor.MiddleLeft, wordWrap = true };
            GUI.Label(new Rect(24, y + 1, w - 160, 44), hint, label);
            var button = CasinoControls.Button(16);
            if (GUI.Button(new Rect(w - 124, y + 6, 108, 34), zh ? "跳过引导" : "Skip guide", button))
                session.SetTutorialStage(0);
        }
        finally { GUI.matrix = previous; }
    }
}
