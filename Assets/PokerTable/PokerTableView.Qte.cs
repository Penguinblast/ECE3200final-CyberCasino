using UnityEngine;
using UnityEngine.UI;

namespace CyberCasino.Poker
{
    public sealed partial class PokerTableView
    {
        internal DealerQte TechniqueQte { get; set; }
        internal bool TechniqueInProgress => TechniqueQte != null && TechniqueQte.Active;
        RectTransform qtePanel, holdFill;
        Text qteTitle, qteHint;
        readonly Image[] qteRings = new Image[6];
        readonly Text[] qteKeys = new Text[6];

        void DrawTechnique()
        {
            var qte = TechniqueQte;
            bool visible = qte != null && qte.Visible;
            if (!visible && !qtePanel) return;
            if (!qtePanel) BuildTechnique();
            qtePanel.parent.gameObject.SetActive(visible);
            if (!visible) return;
            qtePanel.parent.SetAsLastSibling();
            qteTitle.text = qte.Title;
            qteHint.text = qte.Hint;
            qteHint.color = DealerQteArt.HintColor(qte);
            holdFill.sizeDelta = new Vector2(qte.Active && qte.NeedsHold ? 90 * qte.HoldProgress : 0, 3);
            int count = DealerQteArt.KeycapCount(qte);
            float spacing = Mathf.Min(76, 360f / count);
            float scale = Mathf.Min(1f, (spacing - 8) / 64f);
            for (int i = 0; i < qteRings.Length; i++)
            {
                var parent = (RectTransform)qteRings[i].transform.parent;
                parent.gameObject.SetActive(i < count);
                if (i >= count) continue;
                DealerQteArt.Keycap(qte, i, out char key, out Color color, out float fill, out bool hit);
                parent.anchoredPosition = new Vector2(156 + (i - (count - 1) * .5f) * spacing, -36);
                parent.localScale = Vector3.one * scale * (1 + (hit ? qte.Impact * .15f : 0));
                qteKeys[i].text = key.ToString();
                qteKeys[i].color = qteRings[i].color = color;
                qteRings[i].fillAmount = fill;
            }
            if (inspectionDialog && inspectionDialog.activeSelf) inspectionDialog.transform.SetAsLastSibling();
            settingsButton.transform.SetAsLastSibling();
        }

        void BuildTechnique()
        {
            qtePanel = Panel(layout, "Technique timing", 450, 438, 380, 138, DealerQteArt.Gold, DealerQteArt.Disk);
            qteTitle = Label(qtePanel, "Technique", "", 0, 5, 376, 28, 19, Ink, TextAnchor.MiddleCenter);
            qteHint = Label(qtePanel, "Prompt", "", 0, 103, 376, 27, 20, Ink, TextAnchor.MiddleCenter);
            holdFill = Block(qtePanel, "Key hold progress", 143, 131, 0, 3, DealerQteArt.Hold).rectTransform;
            for (int i = 0; i < qteRings.Length; i++)
            {
                var root = Place(qtePanel, "Key " + i, 0, 0, 64, 64);
                var track = Block(root, "Ring track", 0, 0, 64, 64, DealerQteArt.Track);
                track.sprite = DealerQteArt.DiskSprite;
                Block(root, "Key background", 6, 6, 52, 52, DealerQteArt.Disk).sprite = DealerQteArt.DiskSprite;
                var ring = Block(root, "Time remaining", 0, 0, 64, 64, DealerQteArt.Gold);
                ring.sprite = DealerQteArt.RingSprite;
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.fillClockwise = true;
                qteRings[i] = ring;
                qteKeys[i] = Label(root, "Keycap", "", 0, 0, 64, 64, 26, Ink, TextAnchor.MiddleCenter);
            }
        }
    }
}
