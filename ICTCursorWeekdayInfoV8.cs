using System;
using cAlgo.API;
using cAlgo.API.Collections;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;
using System.Globalization;

namespace cAlgo
{
    // Shows weekday + date + time for the bar under the mouse cursor.
    // Time is taken from Bars.OpenTimes[barIndex] (bar open) in UTC
    // and converted to Pakistan Standard Time (UTC+5).
    [Indicator(IsOverlay = true,
        TimeZone = TimeZones.UTC,
        AccessRights = AccessRights.None)]
    public class ICT_Cursor_Weekday_Info : Indicator
    {
        // ---- Corner selection ----
        public enum CursorTextPosition
        {
            TopLeft,
            TopRight,
            BottomLeft,
            BottomRight
        }

        // ---- Weekday format selection ----
        public enum WeekdayDisplay
        {
            Short,  // Mon, Tue, Wed...
            Full    // Monday, Tuesday, Wednesday...
        }

        // ---- Date style selection ----
        public enum DateStyle
        {
            DMY_Slash,   // 04/11/2025
            DMY_Dash,    // 04-11-2025
            MDY_Slash,   // 11/04/2025
            YMD_Dash,    // 2025-11-04
            D_MMM_Y,     // 04 Nov 2025
            D_MMMM_Y,    // 04 November 2025
            MMM_D_Y,     // Nov 04, 2025
            MMMM_D_Y     // November 04, 2025
        }

        // ---- Time style selection ----
        public enum TimeStyle
        {
            H24_HMS,   // 03:00:00
            H24_HM,    // 03:00
            H12_HMS,   // 3:00:00 AM
            H12_HM     // 3:00 AM
        }

        [Parameter("Position", DefaultValue = CursorTextPosition.BottomRight)]
        public CursorTextPosition Position { get; set; }

        [Parameter("Weekday Format", DefaultValue = WeekdayDisplay.Full)]
        public WeekdayDisplay WeekdayFormat { get; set; }

        [Parameter("Date Style", DefaultValue = DateStyle.D_MMMM_Y)]
        public DateStyle DateFormat { get; set; }

        [Parameter("Time Style", DefaultValue = TimeStyle.H12_HM)]
        public TimeStyle TimeFormat { get; set; }

        // ---- Style parameters ----

        [Parameter("Text Color", DefaultValue = "White")]
        public string TextColorName { get; set; }

        [Parameter("Font Size", DefaultValue = 14, MinValue = 6, MaxValue = 30)]
        public int FontSize { get; set; }

        [Parameter("Bold Text", DefaultValue = true)]
        public bool Bold { get; set; }

        // ---- Private fields ----

        private Color _textColor;
        private string _objectName;

        private int _lastBarIndex = -1;
        private bool _cursorOnBar;
        private VerticalAlignment _vAlign;
        private HorizontalAlignment _hAlign;

        protected override void Initialize()
        {
            _textColor = Color.FromName(TextColorName);
            _objectName = "ICT_CursorWeekday_" + Guid.NewGuid().ToString("N");
            SetAlignmentsFromPosition();

            Chart.MouseMove += Chart_MouseMove;
            Chart.MouseLeave += Chart_MouseLeave;
            Bars.BarOpened += Bars_BarOpened;

            UpdateLatestBarLabel();
        }

        private void SetAlignmentsFromPosition()
        {
            switch (Position)
            {
                case CursorTextPosition.TopLeft:
                    _vAlign = VerticalAlignment.Top;
                    _hAlign = HorizontalAlignment.Left;
                    break;

                case CursorTextPosition.TopRight:
                    _vAlign = VerticalAlignment.Top;
                    _hAlign = HorizontalAlignment.Right;
                    break;

                case CursorTextPosition.BottomLeft:
                    _vAlign = VerticalAlignment.Bottom;
                    _hAlign = HorizontalAlignment.Left;
                    break;

                case CursorTextPosition.BottomRight:
                    _vAlign = VerticalAlignment.Bottom;
                    _hAlign = HorizontalAlignment.Right;
                    break;
            }
        }

        private string BuildFormatPattern()
        {
            // Weekday
            string weekdayPattern = WeekdayFormat == WeekdayDisplay.Short ? "ddd" : "dddd";

            // Date
            string datePattern;
            switch (DateFormat)
            {
                case DateStyle.DMY_Slash:
                    datePattern = "dd/MM/yyyy";        // 04/11/2025
                    break;
                case DateStyle.DMY_Dash:
                    datePattern = "dd-MM-yyyy";        // 04-11-2025
                    break;
                case DateStyle.MDY_Slash:
                    datePattern = "MM/dd/yyyy";        // 11/04/2025
                    break;
                case DateStyle.YMD_Dash:
                    datePattern = "yyyy-MM-dd";        // 2025-11-04
                    break;
                case DateStyle.D_MMM_Y:
                    datePattern = "dd MMM yyyy";       // 04 Nov 2025
                    break;
                case DateStyle.D_MMMM_Y:
                    datePattern = "dd MMMM yyyy";      // 04 November 2025
                    break;
                case DateStyle.MMM_D_Y:
                    datePattern = "MMM dd, yyyy";      // Nov 04, 2025
                    break;
                case DateStyle.MMMM_D_Y:
                    datePattern = "MMMM dd, yyyy";     // November 04, 2025
                    break;
                default:
                    datePattern = "dd/MM/yyyy";
                    break;
            }

            // Time
            string timePattern;
            switch (TimeFormat)
            {
                case TimeStyle.H24_HMS:
                    timePattern = "HH:mm:ss";
                    break;
                case TimeStyle.H24_HM:
                    timePattern = "HH:mm";
                    break;
                case TimeStyle.H12_HMS:
                    timePattern = "h:mm:ss tt";
                    break;
                case TimeStyle.H12_HM:
                    timePattern = "h:mm tt";
                    break;
                default:
                    timePattern = "HH:mm:ss";
                    break;
            }

            // Final pattern: Weekday, Date Time
            return weekdayPattern + ", " + datePattern + " " + timePattern;
        }

        private void Chart_MouseMove(ChartMouseEventArgs e)
        {
            double barIndexDouble = e.BarIndex;

            if (double.IsNaN(barIndexDouble))
            {
                _cursorOnBar = false;
                UpdateLatestBarLabel();
                return;
            }

            int index = (int)barIndexDouble;

            if (index < 0 || index >= Bars.Count)
            {
                _cursorOnBar = false;
                UpdateLatestBarLabel();
                return;
            }

            _cursorOnBar = true;

            if (index == _lastBarIndex)
                return;

            _lastBarIndex = index;
            UpdateBarLabel(index);
        }

        private void Chart_MouseLeave(ChartMouseEventArgs e)
        {
            _cursorOnBar = false;
            UpdateLatestBarLabel();
        }

        private void Bars_BarOpened(BarOpenedEventArgs e)
        {
            if (!_cursorOnBar)
                UpdateLatestBarLabel();
        }

        private void UpdateLatestBarLabel()
        {
            if (Bars.Count == 0)
                return;

            int index = Bars.Count - 1;

            if (index == _lastBarIndex)
                return;

            _lastBarIndex = index;
            UpdateBarLabel(index);
        }

        private void UpdateBarLabel(int index)
        {
            DateTime barOpenTime = Bars.OpenTimes[index].AddHours(5);

            string open = Bars.OpenPrices[index].ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture);
            string close = Bars.ClosePrices[index].ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture);
            string high = Bars.HighPrices[index].ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture);
            string low = Bars.LowPrices[index].ToString("F" + Symbol.Digits, CultureInfo.InvariantCulture);

            string formatPattern = BuildFormatPattern();
            string label = "O: " + open +
               " | C: " + close +
               " | H: " + high +
               " | L: " + low +
               " | " + barOpenTime.ToString(formatPattern);

            if (TimeFormat == TimeStyle.H12_HMS || TimeFormat == TimeStyle.H12_HM)
                label = label.Replace(" am", " AM").Replace(" pm", " PM");

            var text = Chart.DrawStaticText(
                _objectName,
                label,
                _vAlign,
                _hAlign,
                _textColor
            );

            text.FontSize = FontSize;
            text.IsBold = Bold;
        }

        public override void Calculate(int index)
        {
            // No bar-by-bar logic; everything is driven by mouse events.
        }

        protected override void OnDestroy()
        {
            Chart.MouseMove -= Chart_MouseMove;
            Chart.MouseLeave -= Chart_MouseLeave;
            Bars.BarOpened -= Bars_BarOpened;

            Chart.RemoveObject(_objectName);
        }
    }
}
