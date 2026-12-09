using System;
using cAlgo.API;
using cAlgo.API.Collections;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace cAlgo
{
    [Indicator(
        IsOverlay = true,
        AccessRights = AccessRights.None)]
    public class ICT_Weekly_Period_Separators : Indicator
    {
        // ===== IPDA DATA RANGE SEPARATORS =====

        // ----- 20-Day IPDA Range -----

        [Parameter("Draw 20-Day IPDA Range", DefaultValue = false, Group = "IPDA 20-Day Range")]
        public bool DrawIpda20 { get; set; }

        [Parameter("20-Day Line Thickness", DefaultValue = 2, MinValue = 1, MaxValue = 5, Group = "IPDA 20-Day Range")]
        public int Ipda20Thickness { get; set; }

        [Parameter("20-Day Line Style", DefaultValue = LineStyle.Lines, Group = "IPDA 20-Day Range")]
        public LineStyle Ipda20Style { get; set; }

        [Parameter("20-Day Line Color", DefaultValue = "Lime", Group = "IPDA 20-Day Range")]
        public string Ipda20ColorName { get; set; }


        // ----- 40-Day IPDA Range -----

        [Parameter("Draw 40-Day IPDA Range", DefaultValue = false, Group = "IPDA 40-Day Range")]
        public bool DrawIpda40 { get; set; }

        [Parameter("40-Day Line Thickness", DefaultValue = 2, MinValue = 1, MaxValue = 5, Group = "IPDA 40-Day Range")]
        public int Ipda40Thickness { get; set; }

        [Parameter("40-Day Line Style", DefaultValue = LineStyle.Lines, Group = "IPDA 40-Day Range")]
        public LineStyle Ipda40Style { get; set; }

        [Parameter("40-Day Line Color", DefaultValue = "Orange", Group = "IPDA 40-Day Range")]
        public string Ipda40ColorName { get; set; }


        // ----- 60-Day IPDA Range -----

        [Parameter("Draw 60-Day IPDA Range", DefaultValue = false, Group = "IPDA 60-Day Range")]
        public bool DrawIpda60 { get; set; }

        [Parameter("60-Day Line Thickness", DefaultValue = 2, MinValue = 1, MaxValue = 5, Group = "IPDA 60-Day Range")]
        public int Ipda60Thickness { get; set; }

        [Parameter("60-Day Line Style", DefaultValue = LineStyle.Lines, Group = "IPDA 60-Day Range")]
        public LineStyle Ipda60Style { get; set; }

        [Parameter("60-Day Line Color", DefaultValue = "Red", Group = "IPDA 60-Day Range")]
        public string Ipda60ColorName { get; set; }

        // ===== MONTHLY PERIOD SEPARATOR =====

        [Parameter("Draw Monthly Period Lines", DefaultValue = true, Group = "Monthly Period Separator")]
        public bool DrawMonthlyLines { get; set; }

        [Parameter("Monthly Line Thickness", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "Monthly Period Separator")]
        public int MonthlyThickness { get; set; }

        [Parameter("Monthly Line Style", DefaultValue = LineStyle.DotsRare, Group = "Monthly Period Separator")]
        public LineStyle MonthlyStyle { get; set; }

        [Parameter("Monthly Line Color", DefaultValue = "Gold", Group = "Monthly Period Separator")]
        public string MonthlyLineColorName { get; set; }

        // ===== PRIMARY (WEEKLY) SEPARATOR =====

        [Parameter("Draw Primary Weekly Lines", DefaultValue = true, Group = "Weekly Period Separator")]
        public bool DrawPrimaryLines { get; set; }

        [Parameter("Week Start Day", DefaultValue = DayOfWeek.Monday, Group = "Weekly Period Separator")]
        public DayOfWeek WeekStartDay { get; set; }

        // Difference between BROKER/SERVER time and the "local" time
        // you want to use for the week/day boundaries.
        //
        // Example:
        //   • Server = UTC (0)
        //   • You want PKT (UTC+5)
        //   => set this to +5
        [Parameter("Server → Local Offset (hours)", DefaultValue = 5, MinValue = -23, MaxValue = 23, Group = "Weekly Period Separator")]
        public int ServerToLocalOffsetHours { get; set; }

        [Parameter("Primary Line Thickness", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "Weekly Period Separator")]
        public int PrimaryThickness { get; set; }

        [Parameter("Primary Line Style", DefaultValue = LineStyle.DotsVeryRare, Group = "Weekly Period Separator")]
        public LineStyle PrimaryStyle { get; set; }

        [Parameter("Primary Line Color", DefaultValue = "Silver", Group = "Weekly Period Separator")]
        public string PrimaryLineColorName { get; set; }


        // ===== SECONDARY DAY SEPARATOR (e.g. Thursday) =====

        [Parameter("Draw Secondary Day Lines", DefaultValue = false, Group = "Secondary Day Separator")]
        public bool DrawSecondaryLines { get; set; }

        [Parameter("Secondary Day of Week", DefaultValue = DayOfWeek.Thursday, Group = "Secondary Day Separator")]
        public DayOfWeek SecondaryDayOfWeek { get; set; }

        [Parameter("Secondary Line Thickness", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "Secondary Day Separator")]
        public int SecondaryThickness { get; set; }

        [Parameter("Secondary Line Style", DefaultValue = LineStyle.DotsVeryRare, Group = "Secondary Day Separator")]
        public LineStyle SecondaryStyle { get; set; }

        [Parameter("Secondary Line Color", DefaultValue = "DarkSlateGray", Group = "Secondary Day Separator")]
        public string SecondaryLineColorName { get; set; }

        // ===== WEEKLY OPEN PRICE LINE =====

        [Parameter("Draw Current Week Open", DefaultValue = false, Group = "Current Weekly Open")]
        public bool DrawCurrentWeekOpen { get; set; }

        [Parameter("Week Open Line Thickness", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "Current Weekly Open")]
        public int WeekOpenThickness { get; set; }

        [Parameter("Week Open Line Style", DefaultValue = LineStyle.Lines, Group = "Current Weekly Open")]
        public LineStyle WeekOpenStyle { get; set; }

        [Parameter("Week Open Line Color", DefaultValue = "White", Group = "Current Weekly Open")]
        public string WeekOpenColorName { get; set; }

        // ===== MONTHLY OPEN PRICE LINE =====

        [Parameter("Draw Current Month Open", DefaultValue = false, Group = "Current Monthly Open")]
        public bool DrawCurrentMonthOpen { get; set; }

        [Parameter("Month Open Line Thickness", DefaultValue = 1, MinValue = 1, MaxValue = 5, Group = "Current Monthly Open")]
        public int MonthOpenThickness { get; set; }

        [Parameter("Month Open Line Style", DefaultValue = LineStyle.Lines, Group = "Current Monthly Open")]
        public LineStyle MonthOpenStyle { get; set; }

        [Parameter("Month Open Line Color", DefaultValue = "Yellow", Group = "Current Monthly Open")]
        public string MonthOpenColorName { get; set; }

        // ===== OPEN PRICE LABEL SETTINGS =====

        [Parameter("Show Open Price Labels", DefaultValue = true, Group = "Open Price Labels")]
        public bool ShowOpenPriceLabels { get; set; }

        [Parameter("Open Label Font Size", DefaultValue = 12, MinValue = 8, MaxValue = 20, Group = "Open Price Labels")]
        public int OpenLabelFontSize { get; set; }

        [Parameter("Right Label Padding (Bars)", DefaultValue = 7, MinValue = 0, MaxValue = 20, Group = "Open Price Labels")]
        public int RightLabelPadding { get; set; }

        
        // ===== FIELDS =====
        private readonly string _instanceId = Guid.NewGuid().ToString("N");

        private string GetObjectName(string name)
        {
            return "ICTWPS_" + _instanceId + "_" + name;
        }

        private Color _primaryColor;
        private Color _secondaryColor;

        private Color _monthlyColor;

        private Color _weekOpenColor;
        private Color _monthOpenColor;

        private Bars _weeklyBars;
        private Bars _monthlyBars;

        // IPDA range data
        private Bars _dailyBars;

        // IPDA range colors
        private Color _ipda20Color;
        private Color _ipda40Color;
        private Color _ipda60Color;

        private int _lastLabelBarIndex = -1;

        private int _lastLabelCalculationIndex = -1;

        private int _lastLiveSeparatorIndex = -1;


        // ===== INITIALIZE =====

        protected override void Initialize()
        {
            _primaryColor   = Color.FromName(PrimaryLineColorName);
            _secondaryColor = Color.FromName(SecondaryLineColorName);

            _monthlyColor = Color.FromName(MonthlyLineColorName);

            _weekOpenColor = Color.FromName(WeekOpenColorName);
            _monthOpenColor = Color.FromName(MonthOpenColorName);

            _weeklyBars = MarketData.GetBars(TimeFrame.Weekly, SymbolName);
            _monthlyBars = MarketData.GetBars(TimeFrame.Monthly, SymbolName);

            _dailyBars = MarketData.GetBars(TimeFrame.Daily, SymbolName);

            // Subscribe to higher-timeframe bar events
            _monthlyBars.BarOpened += MonthlyBars_BarOpened;
            _weeklyBars.BarOpened += WeeklyBars_BarOpened;

            _monthlyBars.Reloaded += HigherTimeframeBars_Reloaded;
            _weeklyBars.Reloaded += HigherTimeframeBars_Reloaded;

            _dailyBars.BarOpened += DailyBars_BarOpened;

            _dailyBars.HistoryLoaded += DailyBars_HistoryChanged;
            _dailyBars.Reloaded += DailyBars_HistoryChanged;

            _ipda20Color = Color.FromName(Ipda20ColorName);
            _ipda40Color = Color.FromName(Ipda40ColorName);
            _ipda60Color = Color.FromName(Ipda60ColorName);

            UpdateIpdaRangeLines();
            UpdateOpenPriceLines();
            UpdateOpenPriceLabels();

            Chart.ScrollChanged += Chart_ScrollChanged;
            Chart.ZoomChanged += Chart_ZoomChanged;
            Chart.SizeChanged += Chart_SizeChanged;

        }

        // ===== MAIN CALCULATION =====

        public override void Calculate(int index)
        {
            if (IsLastBar && index != _lastLabelCalculationIndex)
            {
                _lastLabelCalculationIndex = index;

                if (Chart.LastVisibleBarIndex != _lastLabelBarIndex)
                    UpdateOpenPriceLabels();
            }

            // The current live bar only needs its separator checks once.
            if (IsLastBar)
            {
                if (_lastLiveSeparatorIndex == index)
                    return;

                _lastLiveSeparatorIndex = index;
            }

            // Need at least one previous bar to detect boundaries
            if (index == 0)
                return;

            // Convert SERVER time to "local" detection time
            var currentLocal = Bars.OpenTimes[index].AddHours(ServerToLocalOffsetHours);
            var prevLocal    = Bars.OpenTimes[index - 1].AddHours(ServerToLocalOffsetHours);

            // ----- 1) Weekly Start Separator (e.g. Monday) -----
            if (DrawPrimaryLines &&
                currentLocal.DayOfWeek == WeekStartDay &&
                prevLocal.DayOfWeek != WeekStartDay)
            {
                var name = GetObjectName("wkSep_" + index);

                Chart.DrawVerticalLine(
                    name,
                    Bars.OpenTimes[index],   // actual bar time, cTrader displays with chart timezone
                    _primaryColor,
                    PrimaryThickness,
                    PrimaryStyle
                );
            }

            // ----- 2) Secondary Day Separator (e.g. Thursday) -----
            if (DrawSecondaryLines &&
                currentLocal.DayOfWeek == SecondaryDayOfWeek &&
                prevLocal.DayOfWeek   != SecondaryDayOfWeek)
            {
                var name = GetObjectName("secSep_" + index);

                Chart.DrawVerticalLine(
                    name,
                    Bars.OpenTimes[index],
                    _secondaryColor,
                    SecondaryThickness,
                    SecondaryStyle
                );
            }

            // ----- 3) Monthly Period Separator -----

            if (DrawMonthlyLines &&
                currentLocal.Month != prevLocal.Month)
            {
                var name = GetObjectName("monSep_" + index);

                Chart.DrawVerticalLine(
                    name,
                    Bars.OpenTimes[index],
                    _monthlyColor,
                    MonthlyThickness,
                    MonthlyStyle
                );
            }
        }

        protected override void OnDestroy()
        {
            Chart.ScrollChanged -= Chart_ScrollChanged;
            Chart.ZoomChanged -= Chart_ZoomChanged;
            Chart.SizeChanged -= Chart_SizeChanged;

            if (_dailyBars != null)
            {
                _dailyBars.BarOpened -= DailyBars_BarOpened;
                _dailyBars.HistoryLoaded -= DailyBars_HistoryChanged;
                _dailyBars.Reloaded -= DailyBars_HistoryChanged;
            }

            if (_weeklyBars != null)
            {
                _weeklyBars.BarOpened -= WeeklyBars_BarOpened;
                _weeklyBars.Reloaded -= HigherTimeframeBars_Reloaded;
            }                

            if (_monthlyBars != null)
            {
                _monthlyBars.BarOpened -= MonthlyBars_BarOpened;
                _monthlyBars.Reloaded -= HigherTimeframeBars_Reloaded;
            }                

        }

        private void Chart_ScrollChanged(ChartScrollEventArgs args)
        {
            UpdateOpenPriceLabels();
        }

        private void Chart_ZoomChanged(ChartZoomEventArgs args)
        {
            UpdateOpenPriceLabels();
        }

        private void Chart_SizeChanged(ChartSizeEventArgs args)
        {
            UpdateOpenPriceLabels();
        }

        private void MonthlyBars_BarOpened(BarOpenedEventArgs args)
        {
            // Refresh the current monthly open line and its label.
            UpdateOpenPriceLines();
            UpdateOpenPriceLabels();
        }

        private void WeeklyBars_BarOpened(BarOpenedEventArgs args)
        {
            // Refresh the current weekly open line and its label.
            UpdateOpenPriceLines();
            UpdateOpenPriceLabels();
        }

        private void DailyBars_BarOpened(BarOpenedEventArgs args)
        {
            // A new daily candle has opened.
            // Recalculate the 20/40/60-day IPDA boundaries.
            UpdateIpdaRangeLines();
        }

        private void DailyBars_HistoryChanged(BarsHistoryLoadedEventArgs args)
        {
            UpdateIpdaRangeLines();
        }

        private void HigherTimeframeBars_Reloaded(BarsHistoryLoadedEventArgs args)
        {
            UpdateOpenPriceLines();
            UpdateOpenPriceLabels();
        }

        private void UpdateOpenPriceLines()
        {
            if (DrawCurrentWeekOpen && _weeklyBars != null && _weeklyBars.Count > 0)
            {
                double weeklyOpen = _weeklyBars.OpenPrices.LastValue;

                Chart.DrawHorizontalLine(
                    GetObjectName("currentWeekOpen"),
                    weeklyOpen,
                    _weekOpenColor,
                    WeekOpenThickness,
                    WeekOpenStyle
                );
            }

            if (DrawCurrentMonthOpen && _monthlyBars != null && _monthlyBars.Count > 0)
            {
                double monthlyOpen = _monthlyBars.OpenPrices.LastValue;

                Chart.DrawHorizontalLine(
                    GetObjectName("currentMonthOpen"),
                    monthlyOpen,
                    _monthOpenColor,
                    MonthOpenThickness,
                    MonthOpenStyle
                );
            }

            // Handling Disabled Horizontal Lines Settings
            if (!DrawCurrentWeekOpen)
                Chart.RemoveObject(GetObjectName("currentWeekOpen"));

            if (!DrawCurrentMonthOpen)
                Chart.RemoveObject(GetObjectName("currentMonthOpen"));
        }

        private void UpdateOpenPriceLabels()
        {
            int rightBarIndex = Chart.LastVisibleBarIndex - RightLabelPadding;
            _lastLabelBarIndex = Chart.LastVisibleBarIndex;

            if (!ShowOpenPriceLabels)
            {
                Chart.RemoveObject(GetObjectName("currentWeekOpenLabel"));
                Chart.RemoveObject(GetObjectName("currentMonthOpenLabel"));
                return;
            }

            if (rightBarIndex < 0 || rightBarIndex >= Bars.Count)
            {
                Chart.RemoveObject(GetObjectName("currentWeekOpenLabel"));
                Chart.RemoveObject(GetObjectName("currentMonthOpenLabel"));
                return;
            }

            DateTime labelTime = Bars.OpenTimes[rightBarIndex];

            if (DrawCurrentWeekOpen &&
                _weeklyBars != null &&
                _weeklyBars.Count > 0)
            {
                double weeklyOpen = _weeklyBars.OpenPrices.LastValue;

                var weekLabel = Chart.DrawText(
                    GetObjectName("currentWeekOpenLabel"),
                    "Current Week's Open Price",
                    labelTime,
                    weeklyOpen,
                    _weekOpenColor
                );

                weekLabel.HorizontalAlignment = HorizontalAlignment.Right;
                weekLabel.VerticalAlignment = VerticalAlignment.Center;
                weekLabel.FontSize = OpenLabelFontSize;
                weekLabel.IsBold = true;
            }
            else
            {
                Chart.RemoveObject(GetObjectName("currentWeekOpenLabel"));
            }

            if (DrawCurrentMonthOpen &&
                _monthlyBars != null &&
                _monthlyBars.Count > 0)
            {
                double monthlyOpen = _monthlyBars.OpenPrices.LastValue;

                var monthLabel = Chart.DrawText(
                    GetObjectName("currentMonthOpenLabel"),
                    "Current Month's Open Price",
                    labelTime,
                    monthlyOpen,
                    _monthOpenColor
                );

                monthLabel.HorizontalAlignment = HorizontalAlignment.Right;
                monthLabel.VerticalAlignment = VerticalAlignment.Center;
                monthLabel.FontSize = OpenLabelFontSize;
                monthLabel.IsBold = true;
            }
            else
            {
                Chart.RemoveObject(GetObjectName("currentMonthOpenLabel"));
            }
        }

        private void UpdateIpdaRangeLines()
        {
            if (_dailyBars == null || _dailyBars.Count < 2)
                return;

            // Exclude the currently ongoing daily candle.
            // LastValue refers to the current daily candle,
            // so the last completed daily candle is Count - 2.

            int lastCompletedIndex = _dailyBars.Count - 2;

            DrawIpdaRangeLine(
                DrawIpda20,
                20,
                lastCompletedIndex,
                GetObjectName("ipda20Range"),
                _ipda20Color,
                Ipda20Thickness,
                Ipda20Style
            );

            DrawIpdaRangeLine(
                DrawIpda40,
                40,
                lastCompletedIndex,
                GetObjectName("ipda40Range"),
                _ipda40Color,
                Ipda40Thickness,
                Ipda40Style
            );

            DrawIpdaRangeLine(
                DrawIpda60,
                60,
                lastCompletedIndex,
                GetObjectName("ipda60Range"),
                _ipda60Color,
                Ipda60Thickness,
                Ipda60Style
            );
        }

        private void DrawIpdaRangeLine(
            bool enabled,
            int rangeDays,
            int lastCompletedIndex,
            string objectName,
            Color lineColor,
            int thickness,
            LineStyle style)
        {
            if (!enabled)
            {
                Chart.RemoveObject(objectName);
                return;
            }

            // The first candle of the selected completed-day range.
            int rangeStartIndex = lastCompletedIndex - rangeDays + 1;

            if (rangeStartIndex < 0 ||
                rangeStartIndex >= _dailyBars.Count)
            {
                Chart.RemoveObject(objectName);
                return;
            }

            DateTime rangeStartTime = _dailyBars.OpenTimes[rangeStartIndex];

            Chart.DrawVerticalLine(
                objectName,
                rangeStartTime,
                lineColor,
                thickness,
                style
            );
        }
    }
}
