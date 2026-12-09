using UnityEngine;
using UnityEngine.SceneManagement;

namespace CyberCasino.Poker
{
    [RequireComponent(typeof(PokerTableView))]
    public sealed class PokerTablePreview : MonoBehaviour
    {
        [SerializeField] string lobbyScenePath;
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
            table.Open(anchor);
        }

        void Update()
        {
            if (table == null || !focused || suspended) return;
            if (Input.GetKeyDown(KeyCode.Escape)) table.ToggleSettings();
            table.Tick(Time.unscaledDeltaTime);
        }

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
