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
    /// SCRUM-120: information about the upgrade: building art of the next level, level now -> next,
    /// faster service and more guests at once, price in Coins and the coins the player has / misses.
    /// SCRUM-121: UPGRADE NOW works only when the player can pay; it reports the chosen building
    /// (UpgradeNowPressed) and closes the screen. Without enough coins it is disabled.
    /// SCRUM-123: UPGRADE NOW goes through the upgrade system (GameModel.Upgrade): coins are taken,
    /// the building gets its next level and faster service; a refused upgrade leaves the screen open.
    /// SCRUM-122: LATER closes the suggestion without upgrading; it is not offered again
    /// before the next wave (LaterPressed).
    /// SCRUM-124: after LATER the game goes back to the main island view (GameController.ReturnToMainView).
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
        protected Image _art;
        protected Text _levels, _effect, _price;

        /// <summary>UPGRADE NOW was pressed for this building.</summary>
        public event Action<int> UpgradeNowPressed;
        /// <summary>LATER was pressed (the suggestion was put off).</summary>
        public event Action LaterPressed;

        int _laterForWave = -1;   // wave number the player said LATER for
        /// <summary>The player put the suggestion off for the current wave.</summary>
        public bool PutOff => _laterForWave == _m.WaveNumber;

        public RectTransform Modal => _modal;
        public Text TitleText => _title;
        public Text BodyText => _body;
        public Button UpgradeNowButton => _upgradeNow;
        public Button LaterButton => _later;
        public bool IsOpen => UIFactory.IsOpen(_modal);
        /// <summary>Building the screen recommends, -1 = none.</summary>
        public int SuggestedNeed => _need;
        public Text LevelsText => _levels;
        public Text EffectText => _effect;
        public Text PriceText => _price;

        public void Build(GameModel model, Transform root)
        {
            _m = model;
            _modal = UIFactory.Modal("UpgradeSuggestion", root, new Vector2(900, 640), null, out _content);
            _title = UIFactory.Ribbon(_modal.Find("Panel"), "UPGRADE SUGGESTION", 620);
            _body = UIFactory.Label("Body", _content, "", 30, UIFactory.Brown, Top, new Vector2(0, -50), new Vector2(720, 90));

            // upgrade information: art of the next level on the left, numbers on the right
            _art = UIFactory.Icon("Art", _content, null, Top, new Vector2(-230, -205), 190);
            _levels = UIFactory.Text("Levels", _content, "", 30, UIFactory.Brown, TextAnchor.MiddleLeft, Top, new Vector2(-110, -135), new Vector2(460, 44));
            _levels.rectTransform.pivot = new Vector2(0, 0.5f);
            _effect = UIFactory.Text("Effect", _content, "", 24, UIFactory.Brown, TextAnchor.MiddleLeft, Top, new Vector2(-110, -200), new Vector2(460, 70));
            _effect.rectTransform.pivot = new Vector2(0, 0.5f);
            UIFactory.Icon("Coin", _content, Art.Get("UI/Icons/icon_coin"), Top, new Vector2(-85, -268), 46);
            _price = UIFactory.Text("Price", _content, "", 28, UIFactory.Brown, TextAnchor.MiddleLeft, Top, new Vector2(-55, -268), new Vector2(420, 46));
            _price.rectTransform.pivot = new Vector2(0, 0.5f);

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
            if (PutOff) return;   // LATER: not again before the next wave
            _need = _m.SuggestedUpgrade();
            if (_need < 0) { Close(); return; }   // nothing left to upgrade
            UIFactory.SetText(_body, $"Upgrade the {_m.Cfg.Need(_need).buildingName}\n<size=24>{_m.SuggestionReason(_need)}</size>");
            ShowInfo();
            UpdateUpgradeNow();
            UIFactory.Open(_modal);
        }

        /// <summary>UPGRADE NOW only when the player can pay the upgrade.</summary>
        protected void UpdateUpgradeNow()
        {
            bool can = _need >= 0 && _m.CanUpgrade(_need);
            _upgradeNow.interactable = can;
            var label = _upgradeNow.GetComponentInChildren<Text>();
            if (label != null) UIFactory.SetText(label, can ? "UPGRADE NOW" : "NOT ENOUGH COINS");
        }

        /// <summary>Level now -> next, what it brings and what it costs.</summary>
        protected void ShowInfo()
        {
            int lv = _m.Level(_need), next = lv + 1;
            UIFactory.SetSprite(_art, Art.Building(_m.Cfg, _need, true, false, next));
            UIFactory.SetText(_levels, $"Level {lv}  →  <b>Level {next}</b>");
            UIFactory.SetText(_effect, $"Speed x{_m.LevelSpeedAt(lv):0.##} → <color=#2E7D32>x{_m.LevelSpeedAt(next):0.##}</color>\n" +
                                       $"Guests at once {_m.SlotsAt(lv)} → <color=#2E7D32>{_m.SlotsAt(next)}</color>");
            int cost = _m.UpgradeCost(_need), missing = _m.CoinsMissingForUpgrade(_need);
            UIFactory.SetText(_price, missing > 0
                ? $"{cost} coins   <color=#C0392B><size=22>({missing} missing)</size></color>"
                : $"{cost} coins   <color=#2E7D32><size=22>(you have {_m.S.coins})</size></color>");
        }

        public void Close() => UIFactory.Close(_modal);

        /// <summary>UPGRADE NOW: refused (screen stays) when the upgrade cannot be paid.</summary>
        protected virtual void OnUpgradeNow()
        {
            if (_need < 0 || !_m.CanUpgrade(_need)) { UpdateUpgradeNow(); return; }
            int need = _need;
            if (!_m.Upgrade(need)) { ShowInfo(); UpdateUpgradeNow(); return; }   // upgrade system said no
            Close();
            UpgradeNowPressed?.Invoke(need);
        }

        /// <summary>Presses UPGRADE NOW (for tests and other callers).</summary>
        public void PressUpgradeNow() => OnUpgradeNow();

        /// <summary>LATER: close without upgrading and remember it for this wave.</summary>
        protected virtual void OnLater()
        {
            _laterForWave = _m.WaveNumber;
            Close();
            LaterPressed?.Invoke();
        }

        /// <summary>Presses LATER (for tests and other callers).</summary>
        public void PressLater() => OnLater();
    }
}
