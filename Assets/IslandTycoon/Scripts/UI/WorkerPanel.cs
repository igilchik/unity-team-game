using System;
using UnityEngine;
using UnityEngine.UI;

namespace IslandTycoon
{
    /// <summary>
    /// SCRUM-75: Worker Allocation UI. Tap a building: a panel at the bottom shows its
    /// workers with - / + buttons to take a worker out or send a free one in.
    /// SCRUM-76: moving is allowed before the wave starts.
    /// SCRUM-77: ... and during the wave; + takes a worker from the busiest building if none is free.
    /// SCRUM-78: the panel refreshes after every change of the game (moves, queue during the wave).
    /// SCRUM-83: MOVE takes a worker out of this building; the next tapped building gets him.
    /// SCRUM-84: a building left without a worker says so.
    /// SCRUM-90: shows how fast the building serves with its current workers.
    /// SCRUM-91: during the wave the time left of the current guest and the queue wait follow every worker move.
    /// SCRUM-115: shows the building level and an UPGRADE button with the price (disabled without enough coins).
    /// SCRUM-133: an area for sale (the Pool after Wave 3) shows a BUY button with its price.
    /// </summary>
    public class WorkerPanel : MonoBehaviour
    {
        GameModel _m;
        Func<int> _selected;
        Action<int> _move;
        Action _close, _startTransfer;
        Func<bool> _transferring;
        bool _shownTransfer;
        RectTransform _panel;
        Image _icon;
        Text _title, _info, _workers, _free;
        Button _minus, _plus, _moveTo, _upgrade, _buy;
        Text _buyLabel;
        Text _upgradeLabel;
        int _shown = -2;

        public RectTransform Panel => _panel;
        public Text WorkersText => _workers;
        public Text FreeText => _free;
        public Text InfoText => _info;
        public Button Minus => _minus;
        public Button Plus => _plus;
        public Button MoveTo => _moveTo;
        public Button UpgradeButton => _upgrade;
        public Button BuyButton => _buy;
        public Text TitleText => _title;

        /// <summary>
        /// selected: building shown (-1 = none); move(delta): -1 / +1 worker for it; close: deselect;
        /// startTransfer: MOVE pressed; transferring: waiting for the target building.
        /// </summary>
        public void Build(GameModel model, Transform root, Func<int> selected, Action<int> move, Action close,
            Action startTransfer = null, Func<bool> transferring = null)
        {
            _m = model;
            _selected = selected;
            _move = move;
            _close = close;
            _startTransfer = startTransfer;
            _transferring = transferring ?? (() => false);
            var bottom = new Vector2(0.5f, 0); var left = new Vector2(0, 0.5f); var tl = new Vector2(0, 1); var bl = new Vector2(0, 0);

            var content = UIFactory.Frame("WorkerPanel", root, bottom, new Vector2(0, 10), new Vector2(1100, 300), out _panel, 78f);
            _icon = UIFactory.Icon("Icon", content, null, left, new Vector2(72, 10), 130);
            _title = UIFactory.Text("Title", content, "", 38, UIFactory.Brown, TextAnchor.MiddleLeft, tl, new Vector2(160, -26), new Vector2(560, 56));
            _title.rectTransform.pivot = new Vector2(0, 0.5f);
            _info = UIFactory.Text("Info", content, "", 23, UIFactory.Brown, TextAnchor.MiddleLeft, tl, new Vector2(160, -80), new Vector2(560, 62));
            _info.rectTransform.pivot = new Vector2(0, 0.5f);

            _minus = UIFactory.SignButton("Minus", content, false, bl, new Vector2(205, 48), 96, () => Press(-1));
            _workers = UIFactory.Label("Workers", content, "", 26, UIFactory.Brown, bl, new Vector2(320, 50), new Vector2(130, 76));
            _plus = UIFactory.SignButton("Plus", content, true, bl, new Vector2(435, 48), 96, () => Press(+1));
            _free = UIFactory.Text("Free", content, "", 24, UIFactory.Brown, TextAnchor.MiddleLeft, bl, new Vector2(510, 50), new Vector2(260, 76));
            _free.rectTransform.pivot = new Vector2(0, 0.5f);

            _moveTo = UIFactory.Button("MoveTo", content, "UI/Kit/btn_secondary_teal", "MOVE", 30, new Vector2(1, 1), new Vector2(-84, -88),
                new Vector2(160, 0), () => { _startTransfer?.Invoke(); Refresh(); }, true);

            _upgrade = UIFactory.Button("Upgrade", content, "UI/Kit/btn_primary_orange", "UPGRADE", 24, new Vector2(1, 0), new Vector2(-115, 50),
                new Vector2(210, 0), () => { _m.Upgrade(_selected()); Refresh(); }, true);
            _upgradeLabel = _upgrade.GetComponentInChildren<Text>();
            _buy = UIFactory.Button("BuyArea", content, "UI/Kit/btn_primary_orange", "BUY", 24, new Vector2(1, 0), new Vector2(-115, 50),
                new Vector2(210, 0), () => { _m.BuyArea(_selected()); Refresh(); }, true);
            _buyLabel = _buy.GetComponentInChildren<Text>();

            UIFactory.IconButton("Close", _panel, "UI/Icons/icon_close", "X", new Vector2(1, 1), new Vector2(-6, -6), new Vector2(84, 84), () => _close?.Invoke(), true);
            _panel.gameObject.SetActive(false);
            _m.Changed += Refresh;
        }

        void OnDestroy()
        {
            if (_m != null) _m.Changed -= Refresh;
        }

        void Press(int delta)
        {
            _move?.Invoke(delta);
            Refresh();
        }

        void Update()
        {
            if (_m == null) return;
            int n = _selected();
            if (n != _shown || _transferring() != _shownTransfer) Refresh();
        }

        /// <summary>Shows the selected building and its workers.</summary>
        public void Refresh()
        {
            int n = _selected();
            _shown = n;
            _shownTransfer = _transferring();
            bool show = n >= 0 && n < Needs.Count && _m.Exists(n);
            UIFactory.SetActive(_panel, show);
            if (!show) return;

            var b = _m.B(n);
            var nc = _m.Cfg.Need(n);
            UIFactory.SetSprite(_icon, Art.Get(Art.NeedIcon(_m.Cfg, n)));
            UIFactory.SetActive(_minus, b.unlocked);
            UIFactory.SetActive(_plus, b.unlocked);
            UIFactory.SetActive(_workers, b.unlocked);
            UIFactory.SetActive(_free, b.unlocked);
            UIFactory.SetActive(_moveTo, b.unlocked && _startTransfer != null && b.workers > 0 && !_transferring());
            UIFactory.SetActive(_upgrade, b.unlocked && !_transferring());
            UIFactory.SetActive(_buy, _m.IsAreaForSale(n));

            if (b.unlocked)
            {
                UIFactory.SetText(_title, $"{nc.buildingName}  <size=26><color=#8A5A2B>Lv {_m.Level(n)}/{_m.MaxLevel}</color></size>");
                int cost = _m.UpgradeCost(n);
                if (_upgradeLabel != null)
                    UIFactory.SetText(_upgradeLabel, cost < 0 ? "MAX LEVEL" : $"UPGRADE\n<size=20>{cost} coins</size>");
                _upgrade.interactable = _m.CanUpgrade(n);
                string info;
                if (_transferring()) info = "<color=#1E7B74>Tap the building that gets the worker</color>";
                else
                {
                    info = _m.IsUnstaffed(n)
                        ? $"<color=#C0392B>No worker here! Slow service</color>   ·   {_m.ServiceTime(n):0.#} s / guest   ·   Queue {_m.QueueCount(n)}"
                        : $"Speed x{_m.Speed(n):0.##}   ·   {_m.ServiceTime(n):0.#} s / guest   ·   Queue {_m.QueueCount(n)}";
                    if (_m.InWave)
                        info += $"\n<size=20>Now serving: {_m.ServiceLeft(n):0.0} s left   ·   wait ~{_m.EstimatedWait(n):0} s</size>";
                }
                UIFactory.SetText(_info, info);
                UIFactory.SetText(_workers, $"<size=22>Workers</size>\n{b.workers}");
                UIFactory.SetText(_free, _m.CanMoveWorkers
                    ? $"Free workers: {_m.FreeWorkers}\n<size=20>{(_m.MoveCost == 0 ? "moves are free" : $"move: {_m.MoveCost} coins")}</size>"
                    : "<color=#8A7F70>Move workers before the wave</color>");
                _minus.interactable = _m.CanMoveWorkers && b.workers > 0;
                _plus.interactable = _m.CanPullWorker(n);
                _moveTo.interactable = _m.CanMoveWorkers && _m.CanAffordMove;
            }
            else
            {
                var plot = _m.Plot(n);
                if (_m.IsAreaForSale(n))
                {
                    int price = _m.AreaPrice(n);
                    UIFactory.SetText(_title, $"{nc.buildingName}  <color=#2E7D32>for sale</color>");
                    UIFactory.SetText(_info, _m.CanBuyArea(n)
                        ? $"Buy the area for {price} coins and open the {nc.buildingName}."
                        : $"Price {price} coins · <color=#C0392B>{price - _m.S.coins} coins missing</color>");
                    if (_buyLabel != null) UIFactory.SetText(_buyLabel, $"BUY\n<size=20>{price} coins</size>");
                    _buy.interactable = _m.CanBuyArea(n);
                }
                else
                {
                    UIFactory.SetText(_title, $"{nc.buildingName}  <color=#8A7F70>locked</color>");
                    UIFactory.SetText(_info, plot != null ? $"Locked area · {_m.MilestoneText(n)}" : "Locked area.");
                }
            }
        }
    }
}
