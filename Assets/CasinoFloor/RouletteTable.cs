using System;
using CyberCasino.GuestBehavior;
using UnityEngine;

public sealed class RouletteTable : MonoBehaviour
{
    private GuestCatalog catalog;
    private RouletteGame game;
    private Font font;
    private string loadError;
    private Vector2 scroll;

    public bool IsOpen => game != null || loadError != null;

    private void OnEnable() => CasinoAnchor.TableRequested += Open;
    private void OnDisable() => CasinoAnchor.TableRequested -= Open;

    private void OnDestroy()
    {
        if (font != null)
            Destroy(font);
    }

    private bool Open(CasinoAnchor anchor)
    {
        if (anchor.anchorId != RouletteGame.AnchorId)
            return false;

        try
        {
            if (catalog == null)
            {
                TextAsset asset = Resources.Load<TextAsset>("GuestCatalog");
                if (asset == null)
                    throw new InvalidOperationException("Resources/GuestCatalog.json could not be loaded.");
                catalog = new GuestCatalog(JsonUtility.FromJson<GuestCatalogData>(asset.text));
            }
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "PingFang SC", "Microsoft YaHei", "Noto Sans CJK SC", "WenQuanYi Zen Hei", "Arial" }, 16);
            }
            game = new RouletteGame(catalog);
            scroll = Vector2.zero;
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
        {
            Debug.LogException(exception, this);
            loadError = "Guest catalog unavailable. Check the Console.";
        }
        return true;
    }

    private void Update()
    {
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
            Close();
    }

    private void Close()
    {
        game = null;
        loadError = null;
    }

    private void OnGUI()
    {
        if (!IsOpen)
            return;

        var priorColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = priorColor;

        Font priorFont = GUI.skin.font;
        if (font != null)
            GUI.skin.font = font;

        float width = Mathf.Min(780, Screen.width - 32);
        float height = Mathf.Min(580, Screen.height - 32);
        var area = new Rect((Screen.width - width) / 2, (Screen.height - height) / 2, width, height);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label("轮盘  /  ROULETTE");
        bool close = GUILayout.Button("离桌  [Esc]", GUILayout.Width(110));
        GUILayout.EndHorizontal();

        Action command = null;
        scroll = GUILayout.BeginScrollView(scroll);
        if (game != null)
            command = DrawTable();
        else
            GUILayout.Label(loadError);
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.skin.font = priorFont;
        if (close)
            Close();
        else
            command?.Invoke();
    }

    private Action DrawTable()
    {
        var label = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 15 };
        string round = game.LastNumber.HasValue
            ? $"第 {game.RoundNumber - 1} 局结果：{game.LastNumber}（{NumberColor(game.LastNumber.Value)}）"
            : $"第 {game.RoundNumber} 局";
        GUILayout.Label($"{round}    底注 {RouletteGame.MinimumBet}    红色 1:1  /  零号 35:1", label);
        foreach (GuestState guest in game.Snapshot.Guests)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"{guest.Seat} 号位  {guest.Name} · {guest.Identity}（{guest.Personality}）", label);
            GUILayout.Label(guest.Introduction, label);
            string status = guest.HasLeft ? "已离桌" : guest.Chips < RouletteGame.MinimumBet ? "余额不足" : "在桌";
            GUILayout.Label($"{status}  |  筹码 {guest.Chips}  |  意愿 {guest.BettingWillingness}  |  警觉 {guest.Alertness:0.#}  |  累计赢 {guest.Wins}  |  连输 {guest.ConsecutiveLosses}", label);
            if (guest.LuckySeat.HasValue)
                GUILayout.Label($"幸运座位 {guest.LuckySeat} 号 · 幸运玩法 {OptionName(guest.LuckyOptionId)}", label);
            foreach (BetDecision bet in game.ConfirmedBets)
                if (bet.Guest.Id == guest.Id)
                    GUILayout.Label($"已公开下注：{OptionName(bet.OptionId)} {bet.Amount}", label);
            foreach (RoundSettlement result in game.LastSettlements)
                if (result.GuestId == guest.Id)
                    GUILayout.Label(result.Outcome == GuestRoundOutcome.Win
                        ? $"赢得 {result.ChipDelta}" : $"输掉 {-result.ChipDelta}", label);
            GUILayout.EndVertical();
        }

        foreach (GuestReaction reaction in game.Reactions)
            GUILayout.Label($"{reaction.Guest.Name}：{reaction.Line}", label);

        if (game.Snapshot.Failure != null)
        {
            GUILayout.Label("违规查实。本次牌桌已结束。", label);
            return null;
        }

        if (game.Snapshot.PendingInspection != null)
            return GUILayout.Button("核查刚才的动作") ? (Action)game.ResolveInspection : null;

        return DrawControls();
    }

    private Action DrawControls()
    {
        Action command = null;
        GUILayout.BeginHorizontal();
        if (game.CanConfirmBet && GUILayout.Button("确认下一位下注"))
            command = game.ConfirmNextBet;
        if (game.CanSpin && GUILayout.Button("转动轮盘并结算"))
            command = game.Spin;
        GUILayout.EndHorizontal();

        if (!game.CanConfirmBet && !game.CanSpin)
        {
            GUILayout.Label("当前无人可以下注。离桌后可重新入桌。");
            return null;
        }

        GUILayout.Label("荷官动作");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("提前检查轮盘（全桌看见）"))
            command = () => game.ObserveAction(cheating: false, firstSeatOnly: false);
        if (GUILayout.Button("试图拨动小球（仅 1 号位看见）"))
            command = () => game.ObserveAction(cheating: true, firstSeatOnly: true);
        GUILayout.EndHorizontal();
        return command;
    }

    private static string OptionName(string optionId) => optionId == RouletteGame.Zero ? "零号" : "红色";
    private static string NumberColor(int number) => number == 0 ? "零号" : RouletteGame.IsRed(number) ? "红色" : "黑色";
}
