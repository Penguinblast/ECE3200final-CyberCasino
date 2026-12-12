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
        Image qteResultFlash;
        readonly RectTransform[] qteCaps = new RectTransform[DealerQte.MaxKeycaps];
        readonly Image[] qteRings = new Image[DealerQte.MaxKeycaps];
        readonly Image[] qteFaces = new Image[DealerQte.MaxKeycaps];
        readonly Image[] qteBursts = new Image[DealerQte.MaxKeycaps];
        readonly Image[] qteChecks = new Image[DealerQte.MaxKeycaps];
        readonly Text[] qteKeys = new Text[DealerQte.MaxKeycaps];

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
            qteResultFlash.color = DealerQteArt.Transparent(qteHint.color, qte.Active ? 0 : qte.ResultPulse);
            holdFill.sizeDelta = new Vector2(qte.Active && qte.NeedsHold ? 90 * qte.HoldProgress : 0, 3);
            int count = DealerQteArt.KeycapCount(qte);
            float spacing = Mathf.Min(76, 360f / count);
            float scale = Mathf.Min(1f, (spacing - 8) / 64f);
            for (int i = 0; i < qteRings.Length; i++)
            {
                var cap = qteCaps[i];
                cap.gameObject.SetActive(i < count);
                if (i >= count) continue;
                DealerQteArt.Keycap(qte, i, out char key, out Color color, out float fill, out bool complete);
                float pulse = qte.KeyPulse(i);
                cap.anchoredPosition = new Vector2(188 + (i - (count - 1) * .5f) * spacing + DealerQteArt.KeyShake(qte, i), -68);
                float keyScale = DealerQteArt.KeyScale(pulse);
                cap.localScale = Vector3.one * scale * keyScale;
                qteFaces[i].color = DealerQteArt.KeyFace(color, pulse, complete);
                qteBursts[i].color = DealerQteArt.Transparent(color, pulse);
                qteBursts[i].rectTransform.sizeDelta = Vector2.one * 64 * (1.13f + .46f * (1 - pulse)) / keyScale;
                qteChecks[i].enabled = complete;
                qteKeys[i].text = key.ToString();
                qteKeys[i].color = Color.Lerp(color, Color.white, pulse);
                qteRings[i].color = color;
                qteRings[i].fillAmount = fill;
            }
            if (inspectionDialog && inspectionDialog.activeSelf) inspectionDialog.transform.SetAsLastSibling();
            settingsButton.transform.SetAsLastSibling();
        }

        void BuildTechnique()
        {
            qtePanel = Panel(layout, "Technique timing", 450, 438, 380, 138, DealerQteArt.Gold, DealerQteArt.Disk);
            qteResultFlash = Block(qtePanel, "Result flash", 5, 3, 366, 3, Color.clear);
            qteTitle = Label(qtePanel, "Technique", "", 0, 5, 376, 28, 19, Ink, TextAnchor.MiddleCenter);
            qteHint = Label(qtePanel, "Prompt", "", 0, 103, 376, 27, 20, Ink, TextAnchor.MiddleCenter);
            holdFill = Block(qtePanel, "Key hold progress", 143, 131, 0, 3, DealerQteArt.Hold).rectTransform;
            for (int i = 0; i < qteRings.Length; i++)
            {
                var root = Place(qtePanel, "Key " + i, 0, 0, 64, 64);
                root.pivot = new Vector2(.5f, .5f);
                qteCaps[i] = root;
                var burst = Block(root, "Hit rays", 0, 0, 64, 64, Color.clear);
                var burstRect = burst.rectTransform;
                burstRect.anchorMin = burstRect.anchorMax = burstRect.pivot = new Vector2(.5f, .5f);
                burst.sprite = DealerQteArt.BurstSprite;
                qteBursts[i] = burst;
                var track = Block(root, "Ring track", 0, 0, 64, 64, DealerQteArt.Track);
                track.sprite = DealerQteArt.DiskSprite;
                var face = Block(root, "Key background", 6, 6, 52, 52, DealerQteArt.Disk);
                face.sprite = DealerQteArt.DiskSprite;
                qteFaces[i] = face;
                var ring = Block(root, "Time remaining", 0, 0, 64, 64, DealerQteArt.Gold);
                ring.sprite = DealerQteArt.RingSprite;
                ring.type = Image.Type.Filled;
                ring.fillMethod = Image.FillMethod.Radial360;
                ring.fillOrigin = (int)Image.Origin360.Top;
                ring.fillClockwise = true;
                qteRings[i] = ring;
                qteKeys[i] = Label(root, "Keycap", "", 0, 0, 64, 64, 26, Ink, TextAnchor.MiddleCenter);
                Rect check = DealerQteArt.KeyCheck(new Rect(0, 0, 64, 64));
                qteChecks[i] = Block(root, "Confirmed", check.x, check.y, check.width, check.height, Color.white);
                qteChecks[i].sprite = DealerQteArt.CheckSprite;
            }
        }
    }
}
