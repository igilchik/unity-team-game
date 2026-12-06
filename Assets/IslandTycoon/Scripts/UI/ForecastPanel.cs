using UnityEngine;
using UnityEngine.UI;

namespace IslandTycoon
{
    /// <summary>
    /// SCRUM-29: forecast of the next wave on the right edge of the island view. Before START WAVE it
    /// shows which needs the guests of the coming wave will ask for (icon + name), most wanted first.
    /// </summary>
    public class ForecastPanel : MonoBehaviour
    {
        protected static readonly Vector2 Top = new Vector2(0.5f, 1);
        static readonly Color RowColor = new Color(0.55f, 0.33f, 0.14f, 0.13f);
        protected const float RowStep = 78;

        protected GameModel _m;
        protected RectTransform _panel;
        protected Text _header, _guests;
        protected readonly Image[] _rowBg = new Image[Needs.Count];
        protected readonly Image[] _rowIcon = new Image[Needs.Count];
        protected readonly Text[] _rowName = new Text[Needs.Count];
        protected WaveForecast _forecast;

        public RectTransform Panel => _panel;
        public Text Header => _header;
        public Text GuestsText => _guests;
        public WaveForecast Shown => _forecast;
        public bool IsVisible => _panel != null && _panel.gameObject.activeSelf;
        public bool RowVisible(int need) => _rowBg[need] != null && _rowBg[need].gameObject.activeSelf;
        public string RowName(int need) => _rowName[need].text;

        public void Build(GameModel model, Transform root)
        {
            _m = model;
            var content = UIFactory.Frame("ForecastPanel", root, new Vector2(1, 0.5f), new Vector2(-16, 40), new Vector2(340, 520), out _panel, 70f);
            _panel.pivot = new Vector2(1, 0.5f);
            _panel.GetComponent<Image>().raycastTarget = false;
            _header = UIFactory.Label("Header", content, "NEXT WAVE", 30, UIFactory.Brown, Top, new Vector2(0, -20), new Vector2(270, 44));
            _guests = UIFactory.Label("Guests", content, "", 22, UIFactory.Brown, Top, new Vector2(0, -56), new Vector2(270, 30));

            for (int n = 0; n < Needs.Count; n++)
            {
                var row = UIFactory.Panel("Row_" + (NeedType)n, content, Top, new Vector2(0, -100), new Vector2(266, 70), RowColor);
                row.raycastTarget = false;
                _rowBg[n] = row;
                _rowIcon[n] = UIFactory.Icon("Icon", row.transform, Art.Get(Art.NeedIcon(_m.Cfg, n)), new Vector2(0, 0.5f), new Vector2(38, 0), 58);
                _rowName[n] = UIFactory.Text("Name", row.transform, _m.Cfg.Need(n).displayName, 24, UIFactory.Brown, TextAnchor.MiddleLeft,
                    new Vector2(0, 0.5f), new Vector2(76, 0), new Vector2(180, 34));
                _rowName[n].rectTransform.pivot = new Vector2(0, 0.5f);
                BuildRowExtras(n, row.transform);
            }
            _m.Changed += Refresh;
            Refresh();
        }

        protected virtual void BuildRowExtras(int need, Transform row) { }

        void OnDestroy()
        {
            if (_m != null) _m.Changed -= Refresh;
        }

        /// <summary>Visible only while the resort waits for START WAVE.</summary>
        public virtual void Refresh()
        {
            bool show = _m.CanStartWave;
            UIFactory.SetActive(_panel, show);
            if (!show) return;
            Show(_m.Forecast(_m.S.waveIndex));
        }

        /// <summary>Puts a forecast on the panel: one row per need guests will ask for, most wanted first.</summary>
        public void Show(WaveForecast f)
        {
            _forecast = f;
            UIFactory.SetText(_header, $"NEXT: WAVE {f.wave}");
            UIFactory.SetText(_guests, $"{f.guests} guests");
            for (int n = 0; n < Needs.Count; n++) UIFactory.SetActive(_rowBg[n], f.Requests(n) > 0);
            int i = 0;
            foreach (var nf in f.needs)
            {
                _rowBg[nf.need].rectTransform.anchoredPosition = new Vector2(0, -100 - i * RowStep);
                FillRow(nf);
                i++;
            }
            _panel.sizeDelta = new Vector2(340, 180 + i * RowStep);
        }

        protected virtual void FillRow(NeedForecast nf) { }
    }
}
