using System;
using System.Collections.Generic;
using cAlgo.API;
using cAlgo.API.Internals;

namespace cAlgo.Indicators;

[Indicator( IsOverlay = true, AccessRights = AccessRights.None )]
public partial class MultiTimeframeICTFVGs : Indicator
{
    public enum MitigationType { 
        Touch, 
        Midpoint, 
        Full 
    }


    [Parameter("Mitigation Type", DefaultValue = MitigationType.Midpoint)]
    public MitigationType Mitigation { get; set; }

    // ============================================================
    // STEP 1
    // Core FVG engine only
    //
    // Supported FVG timeframes:
    // Monthly
    // Weekly
    // Daily
    // 4H
    // 1H
    //
    // No drawing yet.
    // No mitigation yet.
    // ============================================================

    // ------------------------------------------------------------
    // FVG DATA MODEL
    // ------------------------------------------------------------

    private sealed class Fvg
    {
        public string TimeframeName { get; }
        public DateTime FormationTime { get; }
        public DateTime ConfirmationTime { get; }

        public double Top { get; }
        public double Bottom { get; }

        public bool IsBullish { get; }

        public bool Active { get; set; }

        // Index of the most recently processed closed candle
        // on this FVG's own timeframe.
        public int LastMitigationTimeframeIndex { get; set; } = -1;

        // ------------------------------------------------------------ 
        // STEP 2 - CHART OBJECTS 
        // ------------------------------------------------------------

        public ChartRectangle Rectangle { get; set; }

        public ChartTrendLine EquilibriumLine { get; set; }

        public ChartText Label { get; set; }

        public double Midpoint =>
            (Top + Bottom) / 2.0;

        public Fvg(
            string timeframeName,
            DateTime formationTime,
            DateTime confirmationTime,
            double top,
            double bottom,
            bool isBullish)
        {
            TimeframeName = timeframeName;
            FormationTime = formationTime;
            ConfirmationTime = confirmationTime;
            Top = top;
            Bottom = bottom;
            IsBullish = isBullish;
            Active = true;
        }

        public string Direction =>
            IsBullish ? "Bullish" : "Bearish";

        public string Description =>
            $"{TimeframeName} {Direction} FVG";
    }

    // ------------------------------------------------------------
    // TIMEFRAME DATA
    // ------------------------------------------------------------

    private sealed class TimeframeData
    {
        public TimeFrame TimeFrame { get; }
        public string Name { get; }
        public Bars Bars { get; }

        public TimeframeData(
            TimeFrame timeFrame,
            string name,
            Bars bars)
        {
            TimeFrame = timeFrame;
            Name = name;
            Bars = bars;
        }
    }

    // ------------------------------------------------------------
    // STORAGE
    // ------------------------------------------------------------

    private readonly List<Fvg> _fvgs = new List<Fvg>();

    // Contains only FVGs that have not yet been mitigated.
    private readonly List<Fvg> _activeFvgs =
        new List<Fvg>();

    // FVGs waiting for their initial chart drawings.
    private readonly Queue<Fvg> _pendingFvgDrawings =
        new Queue<Fvg>();

    // Contains only FVGs that currently have active chart drawings.
    private readonly List<Fvg> _activeDrawnFvgs =
        new List<Fvg>();

    // Maximum number of confirmed candles inspected per HTF.
    // This keeps startup reconstruction bounded and prevents
    // Calculate() from timing out on very large histories.

    private bool _historicalDataProcessed;

    private bool _historyProcessing;
    private bool _drawingsCreated;

    private bool _historyLoading;
    private bool _historyLoadComplete;

    private bool _initialHistoryProcessed;
    
    private bool _monthlyHistoryFinished;
    private bool _weeklyHistoryFinished;
    private bool _dailyHistoryFinished;
    private bool _h4HistoryFinished;
    private bool _h1HistoryFinished;

    private bool _historyExpansionFinished;

    private int _historyLoadPass;

    private readonly HashSet<string> _fvgKeys =
        new HashSet<string>();

    // ------------------------------------------------------------
    // STEP 2 - DRAWING SETTINGS
    // ------------------------------------------------------------

    private const string DrawingPrefix = "MTF_ICT_FVG_";

    // Unique identifier for this indicator instance.
    // Prevents chart-object collisions between multiple copies.
    private readonly string _instanceDrawingId =
        Guid.NewGuid().ToString("N");

    private static readonly Color BullishFill =
        Color.FromArgb(80, Color.Green);

    private static readonly Color BearishFill =
        Color.FromArgb(80, Color.Red);

    private static readonly Color BullishBorder =
        Color.FromArgb(76, 175, 80, 500);

    private static readonly Color BearishBorder =
        Color.FromArgb(255, 82, 82, 500);

    private static readonly Color EquilibriumColor =
        Color.Silver;

    private static readonly Color LabelColor =
        Color.White;

    private TimeframeData _monthly;
    private TimeframeData _weekly;
    private TimeframeData _daily;
    private TimeframeData _h4;
    private TimeframeData _h1;

    // Prevent repeatedly processing the same confirmed
    // HTF candle while Calculate() is being called repeatedly.
    private int _lastMonthlyProcessed = -1;
    private int _lastWeeklyProcessed = -1;
    private int _lastDailyProcessed = -1;
    private int _lastH4Processed = -1;
    private int _lastH1Processed = -1;

    // Last closed candle checked by the live mitigation engine.
    private int _lastMonthlyMitigationClosedIndex = -1;
    private int _lastWeeklyMitigationClosedIndex = -1;
    private int _lastDailyMitigationClosedIndex = -1;
    private int _lastH4MitigationClosedIndex = -1;
    private int _lastH1MitigationClosedIndex = -1;

    // Last chart-bar time used to update drawing coordinates.
    private DateTime _lastDrawingUpdateChartBarTime =
        DateTime.MinValue;

    private int _detectedFvgCount;
    private int _activeFvgCount;

    // ------------------------------------------------------------
    // INITIALIZATION
    // ------------------------------------------------------------

    protected override void Initialize()
    {
        var chartTimeFrame = Bars.TimeFrame;

        if (chartTimeFrame == TimeFrame.Monthly)
        {
            _monthly = CreateTimeframeData(
                TimeFrame.Monthly,
                "Monthly");

            return;
        }

        if (chartTimeFrame == TimeFrame.Weekly)
        {
            _monthly = CreateTimeframeData(
                TimeFrame.Monthly,
                "Monthly");

            _weekly = CreateTimeframeData(
                TimeFrame.Weekly,
                "Weekly");

            return;
        }

        if (chartTimeFrame == TimeFrame.Daily)
        {
            _monthly = CreateTimeframeData(
                TimeFrame.Monthly,
                "Monthly");

            _weekly = CreateTimeframeData(
                TimeFrame.Weekly,
                "Weekly");

            _daily = CreateTimeframeData(
                TimeFrame.Daily,
                "Daily");

            return;
        }

        if (chartTimeFrame == TimeFrame.Hour4)
        {
            _monthly = CreateTimeframeData(
                TimeFrame.Monthly,
                "Monthly");

            _weekly = CreateTimeframeData(
                TimeFrame.Weekly,
                "Weekly");

            _daily = CreateTimeframeData(
                TimeFrame.Daily,
                "Daily");

            _h4 = CreateTimeframeData(
                TimeFrame.Hour4,
                "4H");

            return;
        }

        if (chartTimeFrame == TimeFrame.Hour)
        {
            _monthly = CreateTimeframeData(
                TimeFrame.Monthly,
                "Monthly");

            _weekly = CreateTimeframeData(
                TimeFrame.Weekly,
                "Weekly");

            _daily = CreateTimeframeData(
                TimeFrame.Daily,
                "Daily");

            _h4 = CreateTimeframeData(
                TimeFrame.Hour4,
                "4H");

            _h1 = CreateTimeframeData(
                TimeFrame.Hour,
                "1H");

            return;
        }

        // Any chart timeframe below 1H:
        //
        // Monthly + Weekly + Daily + 4H + 1H

        _monthly = CreateTimeframeData(
            TimeFrame.Monthly,
            "Monthly");

        _weekly = CreateTimeframeData(
            TimeFrame.Weekly,
            "Weekly");

        _daily = CreateTimeframeData(
            TimeFrame.Daily,
            "Daily");

        _h4 = CreateTimeframeData(
            TimeFrame.Hour4,
            "4H");

        _h1 = CreateTimeframeData(
            TimeFrame.Hour,
            "1H");
    }

    private TimeframeData CreateTimeframeData(
        TimeFrame timeFrame,
        string name)
    {
        var bars = MarketData.GetBars(
            timeFrame,
            SymbolName);

        return new TimeframeData(
            timeFrame,
            name,
            bars);
    }

    // ------------------------------------------------------------
    // MAIN CALCULATION ENTRY
    // ------------------------------------------------------------

    public override void Calculate(int index)
    {
        if (_historyProcessing)
            return;

        if (!IsRequiredHistoryReady())
            return;

        // --------------------------------------------------------
        // FIRST INITIALIZATION
        // --------------------------------------------------------

        if (!_historicalDataProcessed)
        {
            // Do not initialise while cTrader is still processing
            // historical chart bars.
            if (!IsLastBar)
                return;

            if (!_initialHistoryProcessed)
            {
                _historyProcessing = true;

                ProcessRelevantTimeframes(index);

                // IMPORTANT:
                // Determine which historical FVGs have already been
                // mitigated BEFORE anything is published visually.
                ProcessHistoricalMitigation();

                _initialHistoryProcessed = true;
                _historicalDataProcessed = true;

                _historyProcessing = false;

                // Start asynchronous history expansion.
                // IMPORTANT: do not draw yet.
                AdvanceHistoryLoading();

                if (_historyExpansionFinished)
                {
                    DrawNewFvgs();
                    UpdateActiveFvgDrawings(index);
                    _drawingsCreated = true;
                }

                return;
            }

            return;
        }

        // --------------------------------------------------------
        // LIVE / NEW BAR PROCESSING
        // --------------------------------------------------------

        if (!_historyExpansionFinished)
            return;

        ProcessNewConfirmedTimeframes();

        ProcessNewFvgMitigation();

        // Draw only newly created active FVGs.
        DrawNewFvgs();

        // Extend active FVGs to the current chart bar.
        UpdateActiveFvgDrawings(index);
    }

    private bool IsRequiredHistoryReady()
    {
        if (Bars.Count < 3)
            return false;

        if (_monthly == null ||
            _monthly.Bars.Count < 3)
            return false;

        if (Bars.TimeFrame == TimeFrame.Monthly)
            return true;

        if (Bars.TimeFrame == TimeFrame.Weekly)
            return _weekly != null &&
                   _weekly.Bars.Count >= 3;

        if (Bars.TimeFrame == TimeFrame.Daily)
            return _weekly != null &&
                   _weekly.Bars.Count >= 3 &&
                   _daily != null &&
                   _daily.Bars.Count >= 3;

        if (Bars.TimeFrame == TimeFrame.Hour4)
            return _weekly != null &&
                   _weekly.Bars.Count >= 3 &&
                   _daily != null &&
                   _daily.Bars.Count >= 3 &&
                   _h4 != null &&
                   _h4.Bars.Count >= 3;

        if (Bars.TimeFrame == TimeFrame.Hour)
            return _weekly != null &&
                   _weekly.Bars.Count >= 3 &&
                   _daily != null &&
                   _daily.Bars.Count >= 3 &&
                   _h4 != null &&
                   _h4.Bars.Count >= 3 &&
                   _h1 != null &&
                   _h1.Bars.Count >= 3;

        return _weekly != null &&
               _weekly.Bars.Count >= 3 &&
               _daily != null &&
               _daily.Bars.Count >= 3 &&
               _h4 != null &&
               _h4.Bars.Count >= 3 &&
               _h1 != null &&
               _h1.Bars.Count >= 3;
    }

    // ------------------------------------------------------------
    // CURRENT CHART TIMEFRAME → REQUIRED FVG TIMEFRAMES
    // ------------------------------------------------------------

    private void ProcessRelevantTimeframes(int chartIndex)
    {
        // The complete drawing layer will use this same hierarchy.
        //
        // Monthly chart:
        //     Monthly
        //
        // Weekly:
        //     Monthly + Weekly
        //
        // Daily:
        //     Monthly + Weekly + Daily
        //
        // 4H:
        //     Monthly + Weekly + Daily + 4H
        //
        // 1H:
        //     Monthly + Weekly + Daily + 4H + 1H
        //
        // Below 1H:
        //     Monthly + Weekly + Daily + 4H + 1H
        //
        // For Step 1 we use the chart period represented by
        // Bars.TimeFrame.

        var chartTimeFrame = Bars.TimeFrame;

        if (chartTimeFrame == TimeFrame.Monthly)
        {
            ProcessTimeframe(_monthly, ref _lastMonthlyProcessed);
            return;
        }

        if (chartTimeFrame == TimeFrame.Weekly)
        {
            ProcessTimeframe(_monthly, ref _lastMonthlyProcessed);
            ProcessTimeframe(_weekly, ref _lastWeeklyProcessed);
            return;
        }

        if (chartTimeFrame == TimeFrame.Daily)
        {
            ProcessTimeframe(_monthly, ref _lastMonthlyProcessed);
            ProcessTimeframe(_weekly, ref _lastWeeklyProcessed);
            ProcessTimeframe(_daily, ref _lastDailyProcessed);
            return;
        }

        if (chartTimeFrame == TimeFrame.Hour4)
        {
            ProcessTimeframe(_monthly, ref _lastMonthlyProcessed);
            ProcessTimeframe(_weekly, ref _lastWeeklyProcessed);
            ProcessTimeframe(_daily, ref _lastDailyProcessed);
            ProcessTimeframe(_h4, ref _lastH4Processed);
            return;
        }

        if (chartTimeFrame == TimeFrame.Hour)
        {
            ProcessTimeframe(_monthly, ref _lastMonthlyProcessed);
            ProcessTimeframe(_weekly, ref _lastWeeklyProcessed);
            ProcessTimeframe(_daily, ref _lastDailyProcessed);
            ProcessTimeframe(_h4, ref _lastH4Processed);
            ProcessTimeframe(_h1, ref _lastH1Processed);
            return;
        }

        // Any timeframe below 1H:
        //
        // Monthly + Weekly + Daily + 4H + 1H

        ProcessTimeframe(_monthly, ref _lastMonthlyProcessed);
        ProcessTimeframe(_weekly, ref _lastWeeklyProcessed);
        ProcessTimeframe(_daily, ref _lastDailyProcessed);
        ProcessTimeframe(_h4, ref _lastH4Processed);
        ProcessTimeframe(_h1, ref _lastH1Processed);
    }

    private void ProcessNewConfirmedTimeframes()
    {
        var chartTimeFrame = Bars.TimeFrame;

        if (chartTimeFrame == TimeFrame.Monthly)
        {
            ProcessTimeframe(
                _monthly,
                ref _lastMonthlyProcessed);

            return;
        }

        if (chartTimeFrame == TimeFrame.Weekly)
        {
            ProcessTimeframe(
                _monthly,
                ref _lastMonthlyProcessed);

            ProcessTimeframe(
                _weekly,
                ref _lastWeeklyProcessed);

            return;
        }

        if (chartTimeFrame == TimeFrame.Daily)
        {
            ProcessTimeframe(
                _monthly,
                ref _lastMonthlyProcessed);

            ProcessTimeframe(
                _weekly,
                ref _lastWeeklyProcessed);

            ProcessTimeframe(
                _daily,
                ref _lastDailyProcessed);

            return;
        }

        if (chartTimeFrame == TimeFrame.Hour4)
        {
            ProcessTimeframe(
                _monthly,
                ref _lastMonthlyProcessed);

            ProcessTimeframe(
                _weekly,
                ref _lastWeeklyProcessed);

            ProcessTimeframe(
                _daily,
                ref _lastDailyProcessed);

            ProcessTimeframe(
                _h4,
                ref _lastH4Processed);

            return;
        }

        if (chartTimeFrame == TimeFrame.Hour)
        {
            ProcessTimeframe(
                _monthly,
                ref _lastMonthlyProcessed);

            ProcessTimeframe(
                _weekly,
                ref _lastWeeklyProcessed);

            ProcessTimeframe(
                _daily,
                ref _lastDailyProcessed);

            ProcessTimeframe(
                _h4,
                ref _lastH4Processed);

            ProcessTimeframe(
                _h1,
                ref _lastH1Processed);

            return;
        }

        // Below 1H

        ProcessTimeframe(
            _monthly,
            ref _lastMonthlyProcessed);

        ProcessTimeframe(
            _weekly,
            ref _lastWeeklyProcessed);

        ProcessTimeframe(
            _daily,
            ref _lastDailyProcessed);

        ProcessTimeframe(
            _h4,
            ref _lastH4Processed);

        ProcessTimeframe(
            _h1,
            ref _lastH1Processed);
    }

    // ------------------------------------------------------------
    // PROCESS ONE HTF
    // ------------------------------------------------------------

    private void ProcessTimeframe(
        TimeframeData timeframe,
        ref int lastProcessedIndex)
    {
        if (timeframe == null)
            return;

        var bars = timeframe.Bars;

        int lastClosedIndex =
            bars.Count - 2;

        if (lastClosedIndex < 2)
            return;

        // ------------------------------------------------------------
        // FIRST PROCESSING
        // ------------------------------------------------------------

        if (lastProcessedIndex < 0)
        {
            for (int i = 2;
                 i <= lastClosedIndex;
                 i++)
            {
                TryCreateFvg(
                    timeframe,
                    i);
            }

            lastProcessedIndex =
                lastClosedIndex;

            return;
        }

        // ------------------------------------------------------------
        // NEWER CONFIRMED CANDLES
        // ------------------------------------------------------------

        if (lastClosedIndex <= lastProcessedIndex)
            return;

        for (int i = lastProcessedIndex + 1;
             i <= lastClosedIndex;
             i++)
        {
            TryCreateFvg(
                timeframe,
                i);
        }

        lastProcessedIndex =
            lastClosedIndex;
    }

    private void RequestMoreHistory(
        TimeframeData timeframe)
    {
        if (timeframe == null)
            return;

        if (_historyLoading)
            return;

        _historyLoading = true;

        _historyLoadPass++;

        timeframe.Bars.LoadMoreHistoryAsync(
            args =>
            {
                _historyLoading = false;

                if (args.Count <= 0)
                {
                    MarkHistoryFinished(timeframe);

                    AdvanceHistoryLoading();

                    if (_historyExpansionFinished)
                    {
                        DrawNewFvgs();
                        UpdateActiveFvgDrawings(Bars.Count - 1);

                        _drawingsCreated = true;
                    }

                    return;
                }

                ProcessNewlyLoadedHistory(
                    timeframe,
                    args.Count);

                AdvanceHistoryLoading();

                if (_historyExpansionFinished)
                {
                    DrawNewFvgs();
                    UpdateActiveFvgDrawings(Bars.Count - 1);

                    _drawingsCreated = true;
                }
            });
    }

    private void ProcessNewlyLoadedHistory(
        TimeframeData timeframe,
        int loadedCount)
    {
        if (timeframe == null)
            return;

        if (loadedCount <= 0)
            return;

        var bars = timeframe.Bars;

        int lastClosedIndex =
            bars.Count - 2;

        if (lastClosedIndex < 2)
            return;

        int lastNewIndex =
            Math.Min(
                loadedCount + 1,
                lastClosedIndex);

        // Remember where this history batch's new FVGs begin.
        int firstNewFvgIndex = _fvgs.Count;

        for (int i = 0;
             i <= lastNewIndex;
             i++)
        {
            TryCreateFvg(
                timeframe,
                i);
        }

        // Older bars were inserted at the beginning of this series.
        // Adjust existing FVG cursors so they still reference
        // the same candles by time.
        for (int i = 0; i < firstNewFvgIndex; i++)
        {
            Fvg existingFvg = _fvgs[i];

            if (existingFvg.TimeframeName != timeframe.Name)
                continue;

            if (existingFvg.LastMitigationTimeframeIndex >= 0)
            {
                existingFvg.LastMitigationTimeframeIndex += loadedCount;
            }
        }

        // ------------------------------------------------------------
        // IMPORTANT:
        // Newly discovered older FVGs must be checked against the
        // historical candles that are now available.
        // ------------------------------------------------------------

        ProcessHistoricalMitigation(firstNewFvgIndex);

        UpdateLastProcessedIndex(
            timeframe,
            lastClosedIndex);
    }

    private void UpdateLastProcessedIndex(
        TimeframeData timeframe,
        int lastProcessedIndex)
    {
        if (timeframe == null)
            return;

        switch (timeframe.Name)
        {
            case "Monthly":
                _lastMonthlyProcessed =
                    lastProcessedIndex;
                break;

            case "Weekly":
                _lastWeeklyProcessed =
                    lastProcessedIndex;
                break;

            case "Daily":
                _lastDailyProcessed =
                    lastProcessedIndex;
                break;

            case "4H":
                _lastH4Processed =
                    lastProcessedIndex;
                break;

            case "1H":
                _lastH1Processed =
                    lastProcessedIndex;
                break;
        }
    }

    private void MarkHistoryFinished(
        TimeframeData timeframe)
    {
        switch (timeframe.Name)
        {
            case "Monthly":
                _monthlyHistoryFinished = true;
                break;

            case "Weekly":
                _weeklyHistoryFinished = true;
                break;

            case "Daily":
                _dailyHistoryFinished = true;
                break;

            case "4H":
                _h4HistoryFinished = true;
                break;

            case "1H":
                _h1HistoryFinished = true;
                break;
        }
    }

    private void AdvanceHistoryLoading()
    {
        if (_historyExpansionFinished)
            return;

        TimeframeData timeframe =
            GetNextHistoryTimeframe();

        if (timeframe == null)
        {
            _historyExpansionFinished = true;
            _historyLoadComplete = true;

            return;
        }

        RequestMoreHistory(timeframe);
    }

    private TimeframeData GetNextHistoryTimeframe()
    {
        var chartTimeFrame = Bars.TimeFrame;

        if (_monthly != null &&
            !_monthlyHistoryFinished)
            return _monthly;

        if (chartTimeFrame == TimeFrame.Monthly)
            return null;

        if (_weekly != null &&
            !_weeklyHistoryFinished)
            return _weekly;

        if (chartTimeFrame == TimeFrame.Weekly)
            return null;

        if (_daily != null &&
            !_dailyHistoryFinished)
            return _daily;

        if (chartTimeFrame == TimeFrame.Daily)
            return null;

        if (_h4 != null &&
            !_h4HistoryFinished)
            return _h4;

        if (chartTimeFrame == TimeFrame.Hour4)
            return null;

        if (_h1 != null &&
            !_h1HistoryFinished)
            return _h1;

        return null;
    }

    // ------------------------------------------------------------
    // EXACT FVG DETECTION
    // ------------------------------------------------------------

    private string CreateFvgKey(
        TimeframeData timeframe,
        int candleCIndex)
    {
        var bars = timeframe.Bars;

        int candleBIndex = candleCIndex - 1;

        double highA = bars.HighPrices[candleCIndex - 2];
        double lowA = bars.LowPrices[candleCIndex - 2];

        double highC = bars.HighPrices[candleCIndex];
        double lowC = bars.LowPrices[candleCIndex];

        bool bullish = lowC > highA;

        bool bearish = highC < lowA;

        if (!bullish && !bearish)
            return null;

        return
            timeframe.Name +
            "|" +
            bars.OpenTimes[candleBIndex].Ticks +
            "|" +
            (bullish ? "BULL" : "BEAR");
    }

    private void TryCreateFvg(
        TimeframeData timeframe,
        int candleCIndex)
    {

        var bars = timeframe.Bars;

        if (candleCIndex < 2 ||
            candleCIndex >= bars.Count)
            return;

        string fvgKey =
            CreateFvgKey(
                timeframe,
                candleCIndex);

        if (fvgKey == null)
            return;

        if (!_fvgKeys.Add(fvgKey))
            return;

        // --------------------------------------------------------
        // Three-candle structure:
        // A = candleCIndex - 2
        // B = candleCIndex - 1
        // C = candleCIndex
        // --------------------------------------------------------

        int candleAIndex = candleCIndex - 2;
        int candleBIndex = candleCIndex - 1;

        double highA = bars.HighPrices[candleAIndex];
        double lowA = bars.LowPrices[candleAIndex];

        double highC = bars.HighPrices[candleCIndex];
        double lowC = bars.LowPrices[candleCIndex];

        // --------------------------------------------------------
        // Bullish FVG:
        // Candle C Low > Candle A High
        // --------------------------------------------------------

        if (lowC > highA)
        {
            var fvg = new Fvg(
                timeframe.Name,
                bars.OpenTimes[candleBIndex],
                bars.OpenTimes[candleCIndex],
                lowC,
                highA,
                true);

            fvg.LastMitigationTimeframeIndex = candleCIndex;

            _fvgs.Add(fvg);
            _activeFvgs.Add(fvg);
            _pendingFvgDrawings.Enqueue(fvg);
            _detectedFvgCount++;

            return;
        }

        // --------------------------------------------------------
        // Bearish FVG:
        // Candle C High < Candle A Low
        // --------------------------------------------------------

        if (highC < lowA)
        {
            var fvg = new Fvg(
                timeframe.Name,
                bars.OpenTimes[candleBIndex],
                bars.OpenTimes[candleCIndex],
                lowA,
                highC,
                false);

            fvg.LastMitigationTimeframeIndex = candleCIndex;

            _fvgs.Add(fvg);
            _activeFvgs.Add(fvg);
            _pendingFvgDrawings.Enqueue(fvg);
            _detectedFvgCount++;

            return;
        }
    }

    // ============================================================
    // STEP 3 - HISTORICAL MITIGATION
    // ============================================================

    private TimeframeData GetTimeframeData(string timeframeName)
    {
        switch (timeframeName)
        {
            case "Monthly":
                return _monthly;

            case "Weekly":
                return _weekly;

            case "Daily":
                return _daily;

            case "4H":
                return _h4;

            case "1H":
                return _h1;

            default:
                return null;
        }
    }

    private void ProcessHistoricalMitigation(
        int startFvgIndex = 0)
    {
        for (int fvgIndex = startFvgIndex;
             fvgIndex < _fvgs.Count;
             fvgIndex++)
        {
            Fvg fvg = _fvgs[fvgIndex];

            if (!fvg.Active)
                continue;

            TimeframeData timeframe =
                GetTimeframeData(fvg.TimeframeName);

            if (timeframe == null)
                continue;

            Bars fvgBars = timeframe.Bars;

            int lastClosedIndex = fvgBars.Count - 2;

            if (lastClosedIndex < 0)
                continue;

            int startIndex =
                FindFirstTimeframeBarAfter(
                    fvgBars,
                    fvg.ConfirmationTime);

            if (startIndex < 0 ||
                startIndex > lastClosedIndex)
            {
                fvg.LastMitigationTimeframeIndex =
                    lastClosedIndex;

                continue;
            }

            for (int i = startIndex;
                 i <= lastClosedIndex;
                 i++)
            {
                if (IsMitigated(
                        fvg,
                        fvgBars.OpenPrices[i],
                        fvgBars.ClosePrices[i],
                        fvgBars.HighPrices[i],
                        fvgBars.LowPrices[i]))
                {
                    fvg.Active = false;
                    _activeFvgs.Remove(fvg);

                    fvg.LastMitigationTimeframeIndex = i;

                    break;
                }
            }

            if (fvg.Active)
            {
                fvg.LastMitigationTimeframeIndex =
                    lastClosedIndex;
            }
        }
    }

    private bool IsMitigated(
        Fvg fvg,
        double candleOpen,
        double candleClose,
        double candleHigh,
        double candleLow)
    {
        double midpoint = fvg.Midpoint;

        double bodyUpper = Math.Max(candleOpen, candleClose);

        double bodyLower = Math.Min(candleOpen, candleClose);

        if (fvg.IsBullish)
        {
            switch (Mitigation)
            {
                case MitigationType.Touch:
                    return candleLow <= fvg.Top;

                case MitigationType.Midpoint:
                    return candleClose <= fvg.Bottom;

                case MitigationType.Full:
                    return candleLow <= fvg.Bottom;

                default:
                    return false;
            }
        }

        switch (Mitigation)
        {
            case MitigationType.Touch:
                return candleHigh >= fvg.Bottom;

            case MitigationType.Midpoint:
                return candleClose >= fvg.Top;

            case MitigationType.Full:
                return candleHigh >= fvg.Top;

            default:
                return false;
        }
    }

    private int FindFirstTimeframeBarAfter(
        Bars bars,
        DateTime time)
    {
        int low = 0;
        int high = bars.Count - 1;

        while (low <= high)
        {
            int middle = low + ((high - low) / 2);

            if (bars.OpenTimes[middle] <= time)
                low = middle + 1;
            else
                high = middle - 1;
        }

        return low < bars.Count ? low : -1;
    }

    private void ProcessNewFvgMitigation()
    {
        int monthlyClosed = _monthly == null ? -1 : _monthly.Bars.Count - 2;

        int weeklyClosed = _weekly == null ? -1 : _weekly.Bars.Count - 2;

        int dailyClosed = _daily == null ? -1 : _daily.Bars.Count - 2;

        int h4Closed = _h4 == null ? -1 : _h4.Bars.Count - 2;

        int h1Closed = _h1 == null ? -1 : _h1.Bars.Count - 2;

        bool hasNewClosedBar =
            monthlyClosed > _lastMonthlyMitigationClosedIndex ||
            weeklyClosed > _lastWeeklyMitigationClosedIndex ||
            dailyClosed > _lastDailyMitigationClosedIndex ||
            h4Closed > _lastH4MitigationClosedIndex ||
            h1Closed > _lastH1MitigationClosedIndex;

        if (!hasNewClosedBar)
            return;

            
        for (int fvgIndex = _activeFvgs.Count - 1;
             fvgIndex >= 0;
             fvgIndex--)
        {
            Fvg fvg = _activeFvgs[fvgIndex];
            
            if (!fvg.Active)
                continue;

            TimeframeData timeframe =
                GetTimeframeData(fvg.TimeframeName);

            if (timeframe == null)
                continue;

            Bars fvgBars = timeframe.Bars;

            int latestClosedIndex = fvgBars.Count - 2;

            if (latestClosedIndex < 0)
                continue;

            int startIndex =
                fvg.LastMitigationTimeframeIndex + 1;

            if (startIndex > latestClosedIndex)
                continue;

            for (int index = startIndex;
                 index <= latestClosedIndex;
                 index++)
            {
                if (!IsMitigated(
                        fvg,
                        fvgBars.OpenPrices[index],
                        fvgBars.ClosePrices[index],
                        fvgBars.HighPrices[index],
                        fvgBars.LowPrices[index]))
                {
                    continue;
                }

                fvg.Active = false;

                fvg.LastMitigationTimeframeIndex = index;

                DeleteFvgDrawing(fvg);

                break;
            }

            if (fvg.Active)
            {
                fvg.LastMitigationTimeframeIndex =
                    latestClosedIndex;
            }
        }


        _lastMonthlyMitigationClosedIndex = monthlyClosed;
        _lastWeeklyMitigationClosedIndex = weeklyClosed;
        _lastDailyMitigationClosedIndex = dailyClosed;
        _lastH4MitigationClosedIndex = h4Closed;
        _lastH1MitigationClosedIndex = h1Closed;

    }

    private void DeleteFvgDrawing(Fvg fvg)
    {
        _activeFvgs.Remove(fvg);
        _activeDrawnFvgs.Remove(fvg);

        if (fvg.Rectangle != null)
        {
            Chart.RemoveObject(
                fvg.Rectangle.Name);

            fvg.Rectangle = null;
        }

        if (fvg.EquilibriumLine != null)
        {
            Chart.RemoveObject(
                fvg.EquilibriumLine.Name);

            fvg.EquilibriumLine = null;
        }

        if (fvg.Label != null)
        {
            Chart.RemoveObject(
                fvg.Label.Name);

            fvg.Label = null;
        }
    }

    // ============================================================
    // STEP 2 - DRAWING ENGINE
    // ============================================================

    private void DrawNewFvgs()
    {
        if (!_historyExpansionFinished)
            return;

        int pendingCount = _pendingFvgDrawings.Count;

        for (int i = 0; i < pendingCount; i++)
        {
            Fvg fvg = _pendingFvgDrawings.Dequeue();

            // Historical mitigation may have made this FVG inactive
            // before the drawing stage.
            if (!fvg.Active)
                continue;

            // Already drawn.
            if (fvg.Rectangle != null)
                continue;

            DrawFvg(fvg);

            if (fvg.Rectangle != null)
            {
                _activeDrawnFvgs.Add(fvg);
            }
            else
            {
                // Keep unsuccessful drawing attempts queued for retry.
                _pendingFvgDrawings.Enqueue(fvg);
            }
        }
    }


    // ------------------------------------------------------------
    // CREATE THE THREE VISUAL OBJECTS
    // ------------------------------------------------------------

    private void DrawFvg(Fvg fvg)
    {
        string id = CreateFvgId(fvg);

        DateTime leftTime = fvg.FormationTime;
        DateTime rightTime = GetCurrentChartTime();

        if (rightTime <= leftTime)
            return;

        Color borderColor =
            fvg.IsBullish
                ? BullishBorder
                : BearishBorder;

        Color fillColor =
            fvg.IsBullish
                ? BullishFill
                : BearishFill;

        // --------------------------------------------------------
        // FVG RECTANGLE
        //
        // IMPORTANT:
        // Use DateTime coordinates for BOTH sides.
        // Do not use bar indexes here.
        // --------------------------------------------------------

        fvg.Rectangle = Chart.DrawRectangle(
            id + "_BOX",
            leftTime,
            fvg.Top,
            rightTime,
            fvg.Bottom,
            borderColor);

        fvg.Rectangle.IsFilled = true;
        fvg.Rectangle.Color = fillColor;

        // --------------------------------------------------------
        // EQUILIBRIUM / MIDPOINT
        //
        // Also use DateTime coordinates so the line uses the
        // exact same X-coordinate system as the rectangle.
        // --------------------------------------------------------

        DateTime midpointTime =
            GetMiddleTime(
                leftTime,
                rightTime);

        fvg.EquilibriumLine = Chart.DrawTrendLine(
            id + "_EQ",
            leftTime,
            fvg.Midpoint,
            rightTime,
            fvg.Midpoint,
            EquilibriumColor,
            1,
            LineStyle.DotsVeryRare);

        // --------------------------------------------------------
        // FVG LABEL
        // --------------------------------------------------------

        fvg.Label = Chart.DrawText(
            id + "_LABEL",
            fvg.Description,
            midpointTime,
            fvg.Midpoint,
            LabelColor);

        fvg.Label.HorizontalAlignment =
            HorizontalAlignment.Center;

        fvg.Label.VerticalAlignment =
            VerticalAlignment.Center;
    }

    // ------------------------------------------------------------
    // UPDATE ALL ACTIVE DRAWINGS
    // ------------------------------------------------------------

    private void UpdateActiveFvgDrawings(int chartIndex)
    {
        if (Bars.Count == 0)
            return;

        DateTime currentTime = Bars.OpenTimes[Bars.Count - 1];

        if (currentTime == _lastDrawingUpdateChartBarTime)
            return;

        _lastDrawingUpdateChartBarTime = currentTime;

        foreach (var fvg in _activeDrawnFvgs)
        {
            if (!fvg.Active)
                continue;

            if (fvg.Rectangle == null)
                continue;

            DateTime leftTime =
                fvg.FormationTime;

            if (currentTime <= leftTime)
                continue;

            // ----------------------------------------------------
            // RECTANGLE
            // ----------------------------------------------------

            fvg.Rectangle.Time1 =
                leftTime;

            fvg.Rectangle.Time2 =
                currentTime;

            fvg.Rectangle.Y1 =
                fvg.Top;

            fvg.Rectangle.Y2 =
                fvg.Bottom;

            // ----------------------------------------------------
            // EQUILIBRIUM LINE
            // ----------------------------------------------------

            if (fvg.EquilibriumLine != null)
            {
                fvg.EquilibriumLine.Time1 =
                    leftTime;

                fvg.EquilibriumLine.Time2 =
                    currentTime;

                fvg.EquilibriumLine.Y1 =
                    fvg.Midpoint;

                fvg.EquilibriumLine.Y2 =
                    fvg.Midpoint;
            }

            // ----------------------------------------------------
            // LABEL
            // ----------------------------------------------------

            if (fvg.Label != null)
            {
                DateTime midpointTime =
                    GetMiddleTime(
                        leftTime,
                        currentTime);

                fvg.Label.Time =
                    midpointTime;

                fvg.Label.Y =
                    fvg.Midpoint;
            }
        }
    }

    // ------------------------------------------------------------
    // CURRENT CHART TIME
    // ------------------------------------------------------------

    private DateTime GetCurrentChartTime()
    {
        if (Bars.Count == 0)
            return Server.Time;

        return Bars.OpenTimes[Bars.Count - 1];
    }


    // ------------------------------------------------------------
    // FIND HORIZONTAL CENTRE BETWEEN TWO TIMES
    // ------------------------------------------------------------

    private static DateTime GetMiddleTime(
        DateTime left,
        DateTime right)
    {
        long ticks =
            left.Ticks +
            ((right.Ticks - left.Ticks) / 2);

        return new DateTime(ticks);
    }


    // ------------------------------------------------------------
    // UNIQUE DRAWING ID
    // ------------------------------------------------------------

    private string CreateFvgId(Fvg fvg)
    {
        return
            DrawingPrefix +
            _instanceDrawingId +
            "_" +
            fvg.TimeframeName +
            "_" +
            fvg.FormationTime.Ticks +
            "_" +
            (fvg.IsBullish ? "BULL" : "BEAR");
    }

    // ------------------------------------------------------------
    // EXACT BOOLEAN FVG HELPERS
    // ------------------------------------------------------------

    private static bool IsBullishFvg(
        double highTwoBarsAgo,
        double currentLow)
    {
        return currentLow > highTwoBarsAgo;
    }

    private static bool IsBearishFvg(
        double lowTwoBarsAgo,
        double currentHigh)
    {
        return currentHigh < lowTwoBarsAgo;
    }

    // ------------------------------------------------------------
    // OPTIONAL DEBUG ACCESSORS FOR STEP 1
    // ------------------------------------------------------------

    private int ActiveFvgCount =>
        CountActiveFvgs();

    private int CountActiveFvgs()
    {
        int count = 0;

        foreach (var fvg in _fvgs)
        {
            if (fvg.Active)
                count++;
        }

        return count;
    }

    // ============================================================
    // STEP 2 - CLEANUP
    // ============================================================

    protected override void OnDestroy()
    {
        foreach (var fvg in _fvgs)
        {
            if (fvg.Rectangle != null)
            {
                Chart.RemoveObject(fvg.Rectangle.Name);
            }

            if (fvg.EquilibriumLine != null)
            {
                Chart.RemoveObject(fvg.EquilibriumLine.Name);
            }

            if (fvg.Label != null)
            {
                Chart.RemoveObject(fvg.Label.Name);
            }
        }

        _fvgs.Clear();
    }
}
