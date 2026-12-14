using UnityEngine;
using UnityEngine.UI;

namespace IslandTycoon
{
    /// <summary>
    /// SCRUM-29: forecast of the next wave on the right edge of the island view. Before START WAVE it
    /// shows which needs the guests of the coming wave will ask for (icon + name), most wanted first.
    /// SCRUM-30: ... and how many requests each need gets (x N) with a bar of its share.
    /// SCRUM-31: follows the current wave: updated when the next wave is ready or an area opens,
    /// hidden while a wave runs; a new forecast pops for a moment.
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
        protected readonly Text[] _rowCount = new Text[Needs.Count];
        protected readonly Image[] _rowBar = new Image[Needs.Count];
        const float BarWidth = 170;
        protected WaveForecast _forecast;
        float _updatedAt = -1f;

        public RectTransform Panel => _panel;
        public Text Header => _header;
        public Text GuestsText => _guests;
        public WaveForecast Shown => _forecast;
        public bool IsVisible => _panel != null && _panel.gameObject.activeSelf;
        public bool RowVisible(int need) => _rowBg[need] != null && _rowBg[need].gameObject.activeSelf;
        public string RowName(int need) => _rowName[need].text;
        public string RowCount(int need) => _rowCount[need].text;
        public float RowBar(int need) => _rowBar[need].rectTransform.sizeDelta.x / BarWidth;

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
                    new Vector2(0, 0.5f), new Vector2(76, 10), new Vector2(150, 30));
                _rowName[n].rectTransform.pivot = new Vector2(0, 0.5f);
                BuildRowExtras(n, row.transform);
            }
            _m.ForecastUpdated += OnForecastUpdated;
            _m.Changed += Refresh;
            Refresh();
        }

        void OnForecastUpdated(WaveForecast f)
        {
            _updatedAt = Time.unscaledTime;
            Refresh();
        }

        void Update()
        {
            if (_panel == null) return;
            float t = _updatedAt < 0 ? 1f : Time.unscaledTime - _updatedAt;
            float k = t < 0.45f ? 1f + Mathf.Sin(t / 0.45f * Mathf.PI) * 0.06f : 1f;
            _panel.localScale = new Vector3(k, k, 1);
        }

        /// <summary>Count of requests on the right, share bar under the name.</summary>
        protected virtual void BuildRowExtras(int need, Transform row)
        {
            _rowCount[need] = UIFactory.Text("Count", row, "", 28, UIFactory.Brown, TextAnchor.MiddleRight,
                new Vector2(1, 0.5f), new Vector2(-12, 8), new Vector2(70, 36));
            _rowCount[need].rectTransform.pivot = new Vector2(1, 0.5f);
            var back = UIFactory.Panel("BarBack", row, new Vector2(0, 0.5f), new Vector2(76, -18), new Vector2(BarWidth, 10), new Color(0.45f, 0.28f, 0.1f, 0.2f));
            back.rectTransform.pivot = new Vector2(0, 0.5f);
            back.raycastTarget = false;
            _rowBar[need] = UIFactory.Panel("Bar", row, new Vector2(0, 0.5f), new Vector2(76, -18), new Vector2(0, 10), UIFactory.Green);
            _rowBar[need].rectTransform.pivot = new Vector2(0, 0.5f);
            _rowBar[need].raycastTarget = false;
        }

        void OnDestroy()
        {
            if (_m == null) return;
            _m.Changed -= Refresh;
            _m.ForecastUpdated -= OnForecastUpdated;
        }

        /// <summary>Visible only while the resort waits for START WAVE.</summary>
        public virtual void Refresh()
        {
            bool show = _m.CanStartWave;
            UIFactory.SetActive(_panel, show);
            if (!show) return;
            var f = _m.CurrentForecast;
            if (f != _forecast) Show(f);   // only redrawn when the forecast changed
        }

        /// <summary>Puts a forecast on the panel: one row per need guests will ask for, most wanted first.</summary>
        public void Show(WaveForecast f)
        {
            _forecast = f;
            UIFactory.SetText(_header, $"NEXT: WAVE {f.wave}");
            UIFactory.SetText(_guests, $"{f.guests} guests · {f.totalRequests} requests");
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

        /// <summary>x N requests and the share bar of one need.</summary>
        protected virtual void FillRow(NeedForecast nf)
        {
            UIFactory.SetText(_rowCount[nf.need], "x" + nf.requests);
            _rowBar[nf.need].rectTransform.sizeDelta = new Vector2(BarWidth * Mathf.Clamp01(nf.share), 10);
        }
    }
}
