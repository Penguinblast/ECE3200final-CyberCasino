using System;
using UnityEngine;
using UnityEngine.UI;

namespace CyberCasino.Poker
{
    public sealed partial class PokerTableView
    {
        private Text linkTitle;
        private Text linkStatus;
        private Button nextHandButton;
        private Action nextHandAction;

        internal void SetLinkStatus(string title, string status)
        {
            EnsureLayout();
            if (linkStatus == null)
            {
                linkTitle = layout.Find("Table title").GetComponent<Text>();
                linkStatus = Label(layout, "Link status", "", 63, 663, 1154, 36, 16, Muted,
                    TextAnchor.MiddleLeft);

                var backdrop = (RectTransform)layout.parent.Find("Room background");
                backdrop.anchorMin = Vector2.zero;
                backdrop.anchorMax = Vector2.one;
                backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;

                layout.Find("Dealer console/Fill/Skill label").GetComponent<Text>().text = "REMOTE OPERATIONS";
            }

            linkTitle.text = title;
            linkStatus.text = status;
        }

        internal void SetNextHand(Action next)
        {
            EnsureLayout();
            if (nextHandButton == null)
            {
                var returnButton = (RectTransform)settlementReturn.transform;
                returnButton.anchoredPosition = new Vector2(32, -183);
                nextHandButton = MakeButton((RectTransform)returnButton.parent, "Next hand", 298, 183,
                    194, 43, () => nextHandAction?.Invoke(), true);
            }

            nextHandAction = next;
            nextHandButton.gameObject.SetActive(next != null);
        }
    }
}
