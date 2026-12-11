using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberCasino.Poker
{
    [RequireComponent(typeof(PokerTableView))]
    public sealed class PokerTablePreview : MonoBehaviour
    {
        [SerializeField] string lobbyScenePath;
        const string RulesSeen = "Casino.PracticeRules.Read";
        readonly CasinoPauseMenu rules = new CasinoPauseMenu();
        PokerTerminal table;
        bool focused = true;
        bool suspended;

        void Start()
        {
            CasinoAudioSettings.StartMusic(gameObject);
            var anchor = gameObject.AddComponent<CasinoAnchor>();
            anchor.anchorId = "table.poker";
            anchor.displayName = "Poker practice";
            table = new PokerTerminal(GetComponent<PokerTableView>(), transform,
                CasinoSession.CreatePractice(), Leave);
            table.PartnerSeat = 0;
            table.RulesRequested += OpenRules;
            table.Open(anchor);
            if (!PlayerPrefs.HasKey(RulesSeen)) OpenRules();
        }

        void Update()
        {
            if (table == null || !focused || suspended) return;
            if (rules.IsOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F1)) rules.Back();
                return;
            }
            if (Input.GetKeyDown(KeyCode.F1))
            {
                if (table.IsPaused) table.ToggleSettings();
                OpenRules();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape)) table.ToggleSettings();
            table.Tick(Time.unscaledDeltaTime);
        }

        void OpenRules()
        {
            if (rules.IsOpen) return;
            table.SetPausedByMenu(true);
            table.CoverWithReward(true);
            rules.OpenRules("table.poker-practice", () =>
            {
                table.SetPausedByMenu(false);
                table.CoverWithReward(false);
                PlayerPrefs.SetInt(RulesSeen, 1);
                PlayerPrefs.Save();
            });
        }

        void OnGUI() => rules.Draw();

        void OnApplicationFocus(bool active) => focused = active;
        void OnApplicationPause(bool paused) => suspended = paused;

        void Leave()
        {
            string scene = CasinoStartupMenu.PracticeOpenedFromMenu ? CasinoStartupMenu.MenuScene : lobbyScenePath;
            CasinoStartupMenu.ClearPracticeEntry();
            SceneManager.LoadScene(scene);
        }
    }
}
