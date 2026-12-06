using System;
using UnityEngine;
using UnityEngine.UI;

namespace IslandTycoon
{
    /// <summary>
    /// SCRUM-118: Upgrade Suggestion screen. Opens between waves, when the next wave is ready
    /// (after Claim Rewards), and offers two choices: UPGRADE NOW and LATER.
    /// SCRUM-119: it recommends one building (GameModel.SuggestedUpgrade) and stays closed when
    /// no building can be upgraded.
    /// </summary>
    public class UpgradeSuggestionView : MonoBehaviour
    {
        protected static readonly Vector2 Top = new Vector2(0.5f, 1);
        protected static readonly Vector2 Bottom = new Vector2(0.5f, 0);

        protected GameModel _m;
        protected RectTransform _modal, _content;
        protected Text _title, _body;
        protected Button _upgradeNow, _later;
        protected int _need = -1;   // recommended building

        public RectTransform Modal => _modal;
        public Text TitleText => _title;
        public Text BodyText => _body;
        public Button UpgradeNowButton => _upgradeNow;
        public Button LaterButton => _later;
        public bool IsOpen => UIFactory.IsOpen(_modal);
        /// <summary>Building the screen recommends, -1 = none.</summary>
        public int SuggestedNeed => _need;

        public void Build(GameModel model, Transform root)
        {
            _m = model;
            _modal = UIFactory.Modal("UpgradeSuggestion", root, new Vector2(900, 640), null, out _content);
            _title = UIFactory.Ribbon(_modal.Find("Panel"), "UPGRADE SUGGESTION", 620);
            _body = UIFactory.Label("Body", _content, "", 30, UIFactory.Brown, Top, new Vector2(0, -60), new Vector2(720, 120));

            _upgradeNow = UIFactory.Button("UpgradeNow", _content, "UI/Kit/btn_primary_orange", "UPGRADE NOW", 36, Bottom, new Vector2(-170, 70),
                new Vector2(320, 0), OnUpgradeNow, true);
            _later = UIFactory.Button("Later", _content, "UI/Kit/btn_secondary_teal", "LATER", 36, Bottom, new Vector2(170, 70),
                new Vector2(260, 0), OnLater, true);

            _m.NextWaveReady += OnNextWaveReady;
            UIFactory.Close(_modal);
        }

        void OnDestroy()
        {
            if (_m != null) _m.NextWaveReady -= OnNextWaveReady;
        }

        /// <summary>The next wave is ready: offer an upgrade before it starts.</summary>
        protected virtual void OnNextWaveReady() => Open();

        public virtual void Open()
        {
            _need = _m.SuggestedUpgrade();
            if (_need < 0) { Close(); return; }   // nothing left to upgrade
            UIFactory.SetText(_body, $"Upgrade the {_m.Cfg.Need(_need).buildingName}\n<size=24>{_m.SuggestionReason(_need)}</size>");
            UIFactory.Open(_modal);
        }

        public void Close() => UIFactory.Close(_modal);

        protected virtual void OnUpgradeNow() => Close();

        protected virtual void OnLater() => Close();
    }
}
