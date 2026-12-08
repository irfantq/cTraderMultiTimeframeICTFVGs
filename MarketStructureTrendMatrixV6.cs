namespace cAlgo.Indicators;
using System;
using cAlgo.API;
using System.Collections.Generic;


[Cloud("BiasClose", "BiasStop", FirstColor = "#FF089981", SecondColor = "#FFF23645", Opacity = 0.15)]
[Indicator(IsOverlay = true, TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
public partial class MarketStructureTrendMatrix : Indicator
{
    [Output("BiasClose", IsVisible = false)]
    public IndicatorDataSeries BiasClose { get; set; }

    [Output("BiasStop", IsVisible = false)]
    public IndicatorDataSeries BiasStop { get; set; }


    [Parameter("Market Structure Length", DefaultValue = 2, MinValue = 1)]
    public int MsLen { get; set; }

    [Parameter("ATR Length", DefaultValue = 14, MinValue = 1)]
    public int AtrLength { get; set; }

    [Parameter("ATR Multiplier", DefaultValue = 4.0, MinValue = 0.1)]
    public double AtrMult { get; set; }

    [Parameter("Target Step (ATR Multiplier)", DefaultValue = 2.0, MinValue = 0.1)]
    public double TargetStepMult { get; set; }

    [Parameter("Show Trailing Stop", DefaultValue = true)]
    public bool ShowStop { get; set; }

    [Parameter("Show Target History", DefaultValue = false)]
    public bool ShowHistory { get; set; }

    [Parameter("Show Targets and Percentages", DefaultValue = false)]
    public bool ShowTargets { get; set; }

    private readonly string _instanceId =
        Guid.NewGuid().ToString("N");

    private readonly HashSet<string> _ownedChartObjectNames =
        new HashSet<string>();

    private StackPanel _biasPanel;

    private string GetObjectName(string name)
    {
        string objectName = "MS_TM_" + _instanceId + "_" + name;

        _ownedChartObjectNames.Add(objectName);

        return objectName;
    }

    private readonly List<string> _targetHistoryObjectNames =
        new List<string>();


    // Latest confirmed pivot values
    private double _pivotHigh = double.NaN;
    private double _pivotLow = double.NaN;

    private int _pivotHighIndex = -1;
    private int _pivotLowIndex = -1;

    // Previous pivot values, used for crossover calculations
    private double _previousPivotHigh = double.NaN;
    private double _previousPivotLow = double.NaN;

    // Pine Script direction: false = bearish, true = bullish
    private bool _direction = false;

    // Last completed candle processed
    private int _lastProcessedClosedIndex = -1;

    private bool _mainHistoryRebuildPending;

    // Internal event and state series for later stages
    private IndicatorDataSeries _bullishChochBars;
    private IndicatorDataSeries _bearishChochBars;
    private IndicatorDataSeries _directionHistory;

    private AverageTrueRange _atr;

    // ATR trailing stop state
    private double _activeAtrTrailingStop = double.NaN;
    private IndicatorDataSeries _atrTrailingStopHistory;

    // Target progression state
    private double _activeEntryPrice = double.NaN;
    private double _activeTarget = double.NaN;
    private int _activeTrendStartIndex = -1;

    // Target history for Stage 3 chart drawing
    private IndicatorDataSeries _activeTargetHistory;
    private IndicatorDataSeries _targetEntryPriceHistory;
    private IndicatorDataSeries _targetTrendStartHistory;
    private IndicatorDataSeries _targetHitBars;
    private IndicatorDataSeries _targetHitPriceHistory;
    private IndicatorDataSeries _targetPercentageHistory;

    // Chart colours matching the TradingView indicator
    private readonly Color _bullColor = Color.FromHex("#FF089981");
    private readonly Color _bearColor = Color.FromHex("#FFF23645");

    private Bars _monthlyBars;
    private Bars _weeklyBars;
    private Bars _dailyBars;
    private Bars _fourHourBars;

    private MarketStructureBias _monthlyBias;
    private MarketStructureBias _weeklyBias;
    private MarketStructureBias _dailyBias;
    private MarketStructureBias _fourHourBias;

    private TextBlock _monthlyBiasValue;
    private TextBlock _weeklyBiasValue;
    private TextBlock _dailyBiasValue;
    private TextBlock _fourHourBiasValue;

    private bool? _lastMonthlyBiasDisplayed;
    private bool? _lastWeeklyBiasDisplayed;
    private bool? _lastDailyBiasDisplayed;
    private bool? _lastFourHourBiasDisplayed;


    protected override void Initialize()
    {
        _bullishChochBars = CreateDataSeries();
        _bearishChochBars = CreateDataSeries();
        _directionHistory = CreateDataSeries();

        _atr = Indicators.AverageTrueRange(
            AtrLength,
            MovingAverageType.WilderSmoothing);

        _atrTrailingStopHistory = CreateDataSeries();

        _activeTargetHistory = CreateDataSeries();
        _targetEntryPriceHistory = CreateDataSeries();
        _targetTrendStartHistory = CreateDataSeries();
        _targetHitBars = CreateDataSeries();
        _targetHitPriceHistory = CreateDataSeries();
        _targetPercentageHistory = CreateDataSeries();

        // Reuse the chart's Bars when its timeframe matches.
        _monthlyBars = Bars.TimeFrame == TimeFrame.Monthly
            ? Bars
            : MarketData.GetBars(TimeFrame.Monthly, SymbolName);

        _weeklyBars = Bars.TimeFrame == TimeFrame.Weekly
            ? Bars
            : MarketData.GetBars(TimeFrame.Weekly, SymbolName);

        _dailyBars = Bars.TimeFrame == TimeFrame.Daily
            ? Bars
            : MarketData.GetBars(TimeFrame.Daily, SymbolName);

        _fourHourBars = Bars.TimeFrame == TimeFrame.Hour4
            ? Bars
            : MarketData.GetBars(TimeFrame.Hour4, SymbolName);

        // Create independent Market Structure calculations.
        _monthlyBias = new MarketStructureBias(_monthlyBars, MsLen);
        _weeklyBias = new MarketStructureBias(_weeklyBars, MsLen);
        _dailyBias = new MarketStructureBias(_dailyBars, MsLen);
        _fourHourBias = new MarketStructureBias(_fourHourBars, MsLen);

        // Process completed candles only.
        _monthlyBias.ProcessClosedBars();
        _weeklyBias.ProcessClosedBars();
        _dailyBias.ProcessClosedBars();
        _fourHourBias.ProcessClosedBars();

        // Subscribe to new timeframe candles.
        _monthlyBars.BarOpened += MonthlyBarOpened;
        _weeklyBars.BarOpened += WeeklyBarOpened;
        _dailyBars.BarOpened += DailyBarOpened;
        _fourHourBars.BarOpened += FourHourBarOpened;

        // Subscribe to history-loaded events
        _monthlyBars.HistoryLoaded += TimeframeHistoryLoaded;
        _weeklyBars.HistoryLoaded += TimeframeHistoryLoaded;
        _dailyBars.HistoryLoaded += TimeframeHistoryLoaded;
        _fourHourBars.HistoryLoaded += TimeframeHistoryLoaded;

        Bars.HistoryLoaded += ChartHistoryLoaded;

        CreateBiasPanel();
        UpdateBiasPanel();
    }

    private void ResetMainCalculationState()
    {
        _pivotHigh = double.NaN;
        _pivotLow = double.NaN;
        _previousPivotHigh = double.NaN;
        _previousPivotLow = double.NaN;

        _pivotHighIndex = -1;
        _pivotLowIndex = -1;

        _direction = false;
        _lastProcessedClosedIndex = -1;

        _activeAtrTrailingStop = double.NaN;

        _activeEntryPrice = double.NaN;
        _activeTarget = double.NaN;
        _activeTrendStartIndex = -1;

        foreach (string objectName in _ownedChartObjectNames)
            Chart.RemoveObject(objectName);

        _ownedChartObjectNames.Clear();
        _targetHistoryObjectNames.Clear();

        for (int i = 0; i < Bars.Count; i++)
        {
            _bullishChochBars[i] = 0;
            _bearishChochBars[i] = 0;
            _directionHistory[i] = 0;

            _atrTrailingStopHistory[i] = double.NaN;

            _activeTargetHistory[i] = double.NaN;
            _targetEntryPriceHistory[i] = double.NaN;
            _targetTrendStartHistory[i] = double.NaN;

            _targetHitBars[i] = 0;
            _targetHitPriceHistory[i] = double.NaN;
            _targetPercentageHistory[i] = double.NaN;

            BiasClose[i] = double.NaN;
            BiasStop[i] = double.NaN;
        }
    }

    public override void Calculate(int index)
    {
        if (_mainHistoryRebuildPending)
        {
            ResetMainCalculationState();
            _mainHistoryRebuildPending = false;
        }

        // The current last bar is still forming.
        // Process only the previously completed bar.
        int closedIndex = index == Bars.Count - 1
            ? index - 1
            : index;

        if (closedIndex < 0)
            return;

        // Process any bars not yet handled, in chronological order.
        for (int i = _lastProcessedClosedIndex + 1; i <= closedIndex; i++)
        {
            ProcessClosedBar(i);
            _lastProcessedClosedIndex = i;
        }
    }

    // Confirmed pivot high
    private bool TryGetConfirmedPivotHigh(
        int confirmationIndex,
        out double pivotPrice,
        out int pivotIndex)
    {
        pivotPrice = double.NaN;
        pivotIndex = -1;

        int candidateIndex = confirmationIndex - MsLen;

        if (candidateIndex < MsLen)
            return false;

        double candidate = Bars.HighPrices[candidateIndex];

        // Check candles to the left.
        for (int i = candidateIndex - MsLen; i < candidateIndex; i++)
        {
            if (Bars.HighPrices[i] > candidate)
                return false;
        }

        // Check candles to the right.
        for (int i = candidateIndex + 1; i <= confirmationIndex; i++)
        {
            if (Bars.HighPrices[i] >= candidate)
                return false;
        }

        pivotPrice = candidate;
        pivotIndex = candidateIndex;

        return true;
    }

    // Confirmed pivot low
    private bool TryGetConfirmedPivotLow(
        int confirmationIndex,
        out double pivotPrice,
        out int pivotIndex)
    {
        pivotPrice = double.NaN;
        pivotIndex = -1;

        int candidateIndex = confirmationIndex - MsLen;

        if (candidateIndex < MsLen)
            return false;

        double candidate = Bars.LowPrices[candidateIndex];

        // Check candles to the left.
        for (int i = candidateIndex - MsLen; i < candidateIndex; i++)
        {
            if (Bars.LowPrices[i] < candidate)
                return false;
        }

        // Check candles to the right.
        for (int i = candidateIndex + 1; i <= confirmationIndex; i++)
        {
            if (Bars.LowPrices[i] <= candidate)
                return false;
        }

        pivotPrice = candidate;
        pivotIndex = candidateIndex;

        return true;
    }

    // Process each completed candle
    private void ProcessClosedBar(int index)
    {
        _bullishChochBars[index] = 0;
        _bearishChochBars[index] = 0;

        // Save previous pivot levels before updating them.
        _previousPivotHigh = _pivotHigh;
        _previousPivotLow = _pivotLow;

        // Update confirmed pivot high.
        if (TryGetConfirmedPivotHigh(index, out double high, out int highIndex))
        {
            _pivotHigh = high;
            _pivotHighIndex = highIndex;
        }

        // Update confirmed pivot low.
        if (TryGetConfirmedPivotLow(index, out double low, out int lowIndex))
        {
            _pivotLow = low;
            _pivotLowIndex = lowIndex;
        }

        // The first bar cannot produce a crossover.
        if (index > 0)
        {
            double close = Bars.ClosePrices[index];
            double previousClose = Bars.ClosePrices[index - 1];

            // Bullish CHoCH: close crosses above confirmed pivot high.
            if (!_direction &&
                !double.IsNaN(_pivotHigh) &&
                !double.IsNaN(_previousPivotHigh) &&
                close > _pivotHigh &&
                previousClose <= _previousPivotHigh)
            {
                _direction = true;
                _bullishChochBars[index] = 1;

                Print("Bullish CHoCH | Bar: {0} | Pivot: {1}",
                    index, _pivotHigh);

                DrawChoch(
                    index,
                    true,
                    _pivotHigh,
                    _pivotHighIndex);
            }

            // Bearish CHoCH: close crosses below confirmed pivot low.
            else if (_direction &&
                     !double.IsNaN(_pivotLow) &&
                     !double.IsNaN(_previousPivotLow) &&
                     close < _pivotLow &&
                     previousClose >= _previousPivotLow)
            {
                _direction = false;
                _bearishChochBars[index] = 1;

                Print("Bearish CHoCH | Bar: {0} | Pivot: {1}",
                    index, _pivotLow);

                DrawChoch(
                    index,
                    false,
                    _pivotLow,
                    _pivotLowIndex);
            }
        }

        // Store direction for later indicator stages.
        _directionHistory[index] = _direction ? 1 : 0;

        UpdateAtrTrailingStop(index);

        DrawAtrTrailingStop(index);

        UpdateTargetProgression(index);
    }

    // ATR helper method
    private double GetClosedAtr(int index)
    {
        if (index < 0 || index >= Bars.Count)
            return double.NaN;

        return _atr.Result[index];
    }

    private double CalculateAtrTrailingStop(
        bool bullish,
        double previousStop,
        double close,
        double atr)
    {
        if (double.IsNaN(atr))
            return previousStop;

        double candidateStop = bullish
            ? close - (atr * AtrMult)
            : close + (atr * AtrMult);

        if (double.IsNaN(previousStop))
            return candidateStop;

        return bullish
            ? Math.Max(previousStop, candidateStop)
            : Math.Min(previousStop, candidateStop);
    }

    private void UpdateAtrTrailingStop(int index)
    {
        double close = Bars.ClosePrices[index];
        double atr = GetClosedAtr(index);

        if (double.IsNaN(atr) || atr <= 0)
        {
            _atrTrailingStopHistory[index] = double.NaN;
            return;
        }

        // A CHoCH starts a new trailing-stop sequence.
        bool bullishChoch = _bullishChochBars[index] == 1;
        bool bearishChoch = _bearishChochBars[index] == 1;

        if (bullishChoch || bearishChoch)
            _activeAtrTrailingStop = double.NaN;

        // Update the stop according to the current direction.
        _activeAtrTrailingStop = CalculateAtrTrailingStop(
            _direction,
            _activeAtrTrailingStop,
            close,
            atr);

        _atrTrailingStopHistory[index] = _activeAtrTrailingStop;
    }

    private void DrawAtrTrailingStop(int index)
    {
        string lineName = GetObjectName("ATR_STOP_LINE_" + index);

        if (!ShowStop)
        {
            Chart.RemoveObject(lineName);

            BiasClose[index] = double.NaN;
            BiasStop[index] = double.NaN;

            return;
        }

        double stop = _atrTrailingStopHistory[index];
        double close = Bars.ClosePrices[index];

        if (double.IsNaN(stop) || double.IsNaN(close))
        {
            Chart.RemoveObject(lineName);

            BiasClose[index] = double.NaN;
            BiasStop[index] = double.NaN;

            return;
        }

        // Supply the two boundaries to cTrader's native cloud.
        BiasClose[index] = close;
        BiasStop[index] = stop;

        bool directionChange =
            index > 0 &&
            _directionHistory[index] != _directionHistory[index - 1];

        bool previousDirectionChange =
            index > 1 &&
            _directionHistory[index - 1] != _directionHistory[index - 2];

        Color trendColor = _direction ? _bullColor : _bearColor;

        // Preserve the existing ATR stop line.
        if (index > 0 &&
            !directionChange &&
            !previousDirectionChange)
        {
            double previousStop = _atrTrailingStopHistory[index - 1];

            if (!double.IsNaN(previousStop))
            {
                Chart.DrawTrendLine(
                    lineName,
                    index - 1,
                    previousStop,
                    index,
                    stop,
                    trendColor,
                    2,
                    LineStyle.Solid);
            }
            else
            {
                Chart.RemoveObject(lineName);
            }
        }
        else
        {
            Chart.RemoveObject(lineName);
        }
    }

    private double CalculateInitialTarget(
        double entryPrice,
        double atr,
        bool bullish)
    {
        if (double.IsNaN(entryPrice) ||
            double.IsNaN(atr) ||
            atr <= 0)
            return double.NaN;

        double distance = atr * TargetStepMult;

        return bullish
            ? entryPrice + distance
            : entryPrice - distance;
    }

    private double CalculateNextTarget(
        double previousTarget,
        double atr,
        bool bullish)
    {
        if (double.IsNaN(previousTarget) ||
            double.IsNaN(atr) ||
            atr <= 0)
            return double.NaN;

        double distance = atr * TargetStepMult;

        return bullish
            ? previousTarget + distance
            : previousTarget - distance;
    }  

    private bool IsTargetHit(
        bool bullish,
        double target,
        double barHigh,
        double barLow)
    {
        if (double.IsNaN(target))
            return false;

        return bullish
            ? barHigh >= target
            : barLow <= target;
    }    

    private double CalculateTargetPercentage(
        double entryPrice,
        double targetPrice)
    {
        if (double.IsNaN(entryPrice) ||
            double.IsNaN(targetPrice) ||
            entryPrice == 0)
            return double.NaN;

        return (targetPrice - entryPrice) / entryPrice * 100.0;
    }

    private void UpdateTargetProgression(int index)
    {
        _targetHitBars[index] = 0;
        _targetHitPriceHistory[index] = double.NaN;
        _targetPercentageHistory[index] = double.NaN;

        if (!ShowTargets)
        {
            Chart.RemoveObject(GetObjectName("ACTIVE_TARGET"));
            ClearTargetHistory();

            _activeTargetHistory[index] = double.NaN;
            _targetEntryPriceHistory[index] = double.NaN;
            _targetTrendStartHistory[index] = double.NaN;

            return;
        }

        double atr = GetClosedAtr(index);

        bool bullishChoch = _bullishChochBars[index] == 1;
        bool bearishChoch = _bearishChochBars[index] == 1;
        bool newTrend = bullishChoch || bearishChoch;

        // A new CHoCH starts a new target sequence.
        if (newTrend)
        {
            Chart.RemoveObject(GetObjectName("ACTIVE_TARGET"));

            if (!ShowHistory)
                ClearTargetHistory();

            if (bullishChoch)
            {
                _activeEntryPrice = _pivotHigh;
                _activeTrendStartIndex = index;

                _activeTarget = CalculateInitialTarget(
                    _activeEntryPrice,
                    atr,
                    true);
            }
            else
            {
                _activeEntryPrice = _pivotLow;
                _activeTrendStartIndex = index;

                _activeTarget = CalculateInitialTarget(
                    _activeEntryPrice,
                    atr,
                    false);
            }
        }

        if (double.IsNaN(_activeEntryPrice) ||
            double.IsNaN(_activeTarget) ||
            _activeTrendStartIndex < 0)
        {
            _activeTargetHistory[index] = double.NaN;
            _targetEntryPriceHistory[index] = _activeEntryPrice;
            _targetTrendStartHistory[index] = _activeTrendStartIndex;

            Chart.RemoveObject(GetObjectName("ACTIVE_TARGET"));
            return;
        }

        bool targetHit = IsTargetHit(
            _direction,
            _activeTarget,
            Bars.HighPrices[index],
            Bars.LowPrices[index]);

        if (targetHit)
        {
            double hitTarget = _activeTarget;

            _targetHitBars[index] = 1;
            _targetHitPriceHistory[index] = hitTarget;

            _targetPercentageHistory[index] =
                CalculateTargetPercentage(
                    _activeEntryPrice,
                    hitTarget);

            // Convert the active target into a historical target.
            Chart.RemoveObject(GetObjectName("ACTIVE_TARGET"));

            DrawHistoricalTarget(
                index,
                hitTarget,
                _targetPercentageHistory[index],
                _direction);

            // Advance to the next target using this candle's ATR.
            _activeTarget = CalculateNextTarget(
                hitTarget,
                atr,
                _direction);

            Print(
                "{0} Target Hit | Bar: {1} | Price: {2} | Percentage: {3:F2}%",
                _direction ? "Bullish" : "Bearish",
                index,
                hitTarget,
                _targetPercentageHistory[index]);
        }

        // Draw or update the next active target.
        DrawActiveTarget(index);

        _activeTargetHistory[index] = _activeTarget;
        _targetEntryPriceHistory[index] = _activeEntryPrice;
        _targetTrendStartHistory[index] = _activeTrendStartIndex;
    }

    private void DrawActiveTarget(int index)
    {
        Chart.RemoveObject(GetObjectName("ACTIVE_TARGET"));

        if (double.IsNaN(_activeTarget) ||
            _activeTrendStartIndex < 0)
            return;

        Color targetColor = _direction
            ? _bullColor
            : _bearColor;

        // Initial target is fully opaque.
        // Subsequent targets use approximately 40% transparency.
        if (_targetHitBars[index] == 1)
            targetColor = Color.FromArgb(153, targetColor);

        Chart.DrawTrendLine(
            GetObjectName("ACTIVE_TARGET"),
            _activeTrendStartIndex,
            _activeTarget,
            index + 10,
            _activeTarget,
            targetColor,
            1,
            LineStyle.Solid);
    }

    private void DrawHistoricalTarget(
        int index,
        double targetPrice,
        double percentage,
        bool bullish)
    {
        string lineName = GetObjectName("TARGET_HISTORY_LINE_" + index);
        string labelName = GetObjectName("TARGET_HISTORY_LABEL_" + index);

        Color targetColor = bullish ? _bullColor : _bearColor;

        Chart.DrawTrendLine(
            lineName,
            _activeTrendStartIndex,
            targetPrice,
            index,
            targetPrice,
            targetColor,
            1,
            LineStyle.Dots);

        string percentageText = bullish
            ? "+" + percentage.ToString("0.##") + "%"
            : percentage.ToString("0.##") + "%";

        Chart.DrawText(
            labelName,
            percentageText,
            _activeTrendStartIndex,
            targetPrice,
            targetColor);

        _targetHistoryObjectNames.Add(lineName);
        _targetHistoryObjectNames.Add(labelName);
    }

    private void ClearTargetHistory()
    {
        foreach (string objectName in _targetHistoryObjectNames)
            Chart.RemoveObject(objectName);

        _targetHistoryObjectNames.Clear();
    }

    private void DrawChoch(
        int index,
        bool bullish,
        double pivotPrice,
        int pivotIndex)
    {
        if (pivotIndex < 0 || double.IsNaN(pivotPrice))
            return;

        Color colour = bullish ? _bullColor : _bearColor;

        string direction = bullish ? "Bullish" : "Bearish";
        string lineName = GetObjectName("CHOCH_LINE_" + index);
        string textName = GetObjectName("CHOCH_TEXT_" + index);

        // Draw the broken market-structure level.
        Chart.DrawTrendLine(
            lineName,
            pivotIndex,
            pivotPrice,
            index,
            pivotPrice,
            colour,
            2,
            LineStyle.Solid);

        // Place the CHoCH label halfway along the line.
        int labelIndex = (pivotIndex + index) / 2;

        Chart.DrawText(
            textName,
            bullish ? "ChoCh ↑" : "ChoCh ↓",
            labelIndex,
            pivotPrice,
            colour);
    }

    private void CreateBiasPanel()
    {
        _biasPanel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = 10
        };

        _biasPanel.AddChild(CreateBiasRow("Monthly Bias:", out _monthlyBiasValue));
        _biasPanel.AddChild(CreateBiasRow("Weekly Bias:", out _weeklyBiasValue));
        _biasPanel.AddChild(CreateBiasRow("Daily Bias:", out _dailyBiasValue));
        _biasPanel.AddChild(CreateBiasRow("4 Hours Bias:", out _fourHourBiasValue));

        Chart.AddControl(_biasPanel);
    }

    private StackPanel CreateBiasRow(string label, out TextBlock value)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal
        };

        row.AddChild(new TextBlock
        {
            Text = label,
            ForegroundColor = Color.White,
            FontWeight = FontWeight.Bold,
            FontSize = 14,
            Padding = new Thickness(0, 2, 0, 2)
        });

        value = new TextBlock
        {
            Text = " Bearish ↓",
            ForegroundColor = Color.Red,
            FontWeight = FontWeight.Bold,
            FontSize = 14,
            Padding = new Thickness(0, 2, 0, 2)
        };

        row.AddChild(value);

        return row;
    }

    private void UpdateBiasPanel()
    {
        UpdateBiasValue(
            _monthlyBiasValue,
            _monthlyBias.IsBullish,
            ref _lastMonthlyBiasDisplayed);

        UpdateBiasValue(
            _weeklyBiasValue,
            _weeklyBias.IsBullish,
            ref _lastWeeklyBiasDisplayed);

        UpdateBiasValue(
            _dailyBiasValue,
            _dailyBias.IsBullish,
            ref _lastDailyBiasDisplayed);

        UpdateBiasValue(
            _fourHourBiasValue,
            _fourHourBias.IsBullish,
            ref _lastFourHourBiasDisplayed);
    }

    private void UpdateBiasValue(
        TextBlock textBlock,
        bool bullish,
        ref bool? lastDisplayedBias)
    {
        if (textBlock == null)
            return;

        // Skip UI updates when the Bias has not changed.
        if (lastDisplayedBias.HasValue &&
            lastDisplayedBias.Value == bullish)
            return;

        textBlock.Text = bullish
            ? " Bullish ↑"
            : " Bearish ↓";

        textBlock.ForegroundColor = bullish
            ? _bullColor
            : _bearColor;

        textBlock.FontWeight = FontWeight.Bold;

        lastDisplayedBias = bullish;
    }

    private void MonthlyBarOpened(BarOpenedEventArgs args)
    {
        _monthlyBias.ProcessClosedBars();
        UpdateBiasPanel();
    }

    private void WeeklyBarOpened(BarOpenedEventArgs args)
    {
        _weeklyBias.ProcessClosedBars();
        UpdateBiasPanel();
    }

    private void DailyBarOpened(BarOpenedEventArgs args)
    {
        _dailyBias.ProcessClosedBars();
        UpdateBiasPanel();
    }

    private void FourHourBarOpened(BarOpenedEventArgs args)
    {
        _fourHourBias.ProcessClosedBars();
        UpdateBiasPanel();
    }    

    private void ChartHistoryLoaded(BarsHistoryLoadedEventArgs args)
    {
        if (args?.Bars == null ||
            !ReferenceEquals(args.Bars, Bars) ||
            args.Count <= 0)
            return;

        _mainHistoryRebuildPending = true;
    }

    private void TimeframeHistoryLoaded(
        BarsHistoryLoadedEventArgs args)
    {
        if (args?.Bars == null || args.Count <= 0)
            return;

        Bars loadedBars = args.Bars;

        if (ReferenceEquals(loadedBars, _monthlyBars))
        {
            _monthlyBias = new MarketStructureBias(
                _monthlyBars, MsLen);

            _monthlyBias.ProcessClosedBars();
        }
        else if (ReferenceEquals(loadedBars, _weeklyBars))
        {
            _weeklyBias = new MarketStructureBias(
                _weeklyBars, MsLen);

            _weeklyBias.ProcessClosedBars();
        }
        else if (ReferenceEquals(loadedBars, _dailyBars))
        {
            _dailyBias = new MarketStructureBias(
                _dailyBars, MsLen);

            _dailyBias.ProcessClosedBars();
        }
        else if (ReferenceEquals(loadedBars, _fourHourBars))
        {
            _fourHourBias = new MarketStructureBias(
                _fourHourBars, MsLen);

            _fourHourBias.ProcessClosedBars();
        }
        else
        {
            return;
        }

        UpdateBiasPanel();
    }

    protected override void OnDestroy()
    {
        _monthlyBars.BarOpened -= MonthlyBarOpened;
        _weeklyBars.BarOpened -= WeeklyBarOpened;
        _dailyBars.BarOpened -= DailyBarOpened;
        _fourHourBars.BarOpened -= FourHourBarOpened;

        _monthlyBars.HistoryLoaded -= TimeframeHistoryLoaded;
        _weeklyBars.HistoryLoaded -= TimeframeHistoryLoaded;
        _dailyBars.HistoryLoaded -= TimeframeHistoryLoaded;
        _fourHourBars.HistoryLoaded -= TimeframeHistoryLoaded;

        Bars.HistoryLoaded -= ChartHistoryLoaded;

        if (_biasPanel != null)
            Chart.RemoveControl(_biasPanel);

        foreach (string objectName in _ownedChartObjectNames)
            Chart.RemoveObject(objectName);

        _ownedChartObjectNames.Clear();

        base.OnDestroy();
    }

    private sealed class MarketStructureBias
    {
        private readonly Bars _bars;
        private readonly int _length;

        private int _lastProcessedIndex = -1;

        private double _pivotHigh = double.NaN;
        private double _pivotLow = double.NaN;

        private double _previousPivotHigh = double.NaN;
        private double _previousPivotLow = double.NaN;

        private bool _direction = false;

        public bool IsBullish
        {
            get { return _direction; }
        }

        public MarketStructureBias(Bars bars, int length)
        {
            _bars = bars;
            _length = length;
        }

        public void ProcessClosedBars()
        {
            int lastClosedIndex = _bars.Count - 2;

            for (int i = _lastProcessedIndex + 1;
                 i <= lastClosedIndex;
                 i++)
            {
                ProcessBar(i);
                _lastProcessedIndex = i;
            }
        }

        private void ProcessBar(int index)
        {
            _previousPivotHigh = _pivotHigh;
            _previousPivotLow = _pivotLow;

            int candidateIndex = index - _length;

            if (candidateIndex >= _length)
            {
                double candidateHigh = _bars.HighPrices[candidateIndex];
                bool validHigh = true;

                for (int i = candidateIndex - _length;
                     i < candidateIndex;
                     i++)
                {
                    if (_bars.HighPrices[i] > candidateHigh)
                    {
                        validHigh = false;
                        break;
                    }
                }

                if (validHigh)
                {
                    for (int i = candidateIndex + 1; i <= index; i++)
                    {
                        if (_bars.HighPrices[i] >= candidateHigh)
                        {
                            validHigh = false;
                            break;
                        }
                    }
                }

                if (validHigh)
                    _pivotHigh = candidateHigh;


                double candidateLow = _bars.LowPrices[candidateIndex];
                bool validLow = true;

                for (int i = candidateIndex - _length;
                     i < candidateIndex;
                     i++)
                {
                    if (_bars.LowPrices[i] < candidateLow)
                    {
                        validLow = false;
                        break;
                    }
                }

                if (validLow)
                {
                    for (int i = candidateIndex + 1; i <= index; i++)
                    {
                        if (_bars.LowPrices[i] <= candidateLow)
                        {
                            validLow = false;
                            break;
                        }
                    }
                }

                if (validLow)
                    _pivotLow = candidateLow;
            }

            if (index == 0)
                return;

            double close = _bars.ClosePrices[index];
            double previousClose = _bars.ClosePrices[index - 1];

            if (!_direction &&
                !double.IsNaN(_pivotHigh) &&
                !double.IsNaN(_previousPivotHigh) &&
                close > _pivotHigh &&
                previousClose <= _previousPivotHigh)
            {
                _direction = true;
            }
            else if (_direction &&
                     !double.IsNaN(_pivotLow) &&
                     !double.IsNaN(_previousPivotLow) &&
                     close < _pivotLow &&
                     previousClose >= _previousPivotLow)
            {
                _direction = false;
            }
        }
    }
}
