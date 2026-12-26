using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Assets.Scripts.Vizzy.CodeUi
{
    /// <summary>
    /// Numeric view over a parsed telemetry CSV file.
    /// This type is intentionally free of UnityEngine and safe to call from editor code.
    /// </summary>
    internal sealed class TelemetryTable
    {
        /// <summary>
        /// Every column in source order. Header text is trimmed and made unique
        /// (duplicates get a "_2", "_3", ... suffix). Missing or empty headers and
        /// headerless files use "Column1", "Column2", ...
        /// Non-numeric columns are represented here, but not in <see cref="Columns"/>.
        /// </summary>
        public List<string> Headers = new List<string>();

        /// <summary>
        /// Numeric columns only, keyed by header. Every value array has length <see cref="RowCount"/>.
        /// Empty or non-numeric cells inside a numeric column are stored as 0.0.
        /// </summary>
        public Dictionary<string, double[]> Columns = new Dictionary<string, double[]>(StringComparer.Ordinal);

        /// <summary>Number of data rows that were kept (header row excluded).</summary>
        public int RowCount;

        /// <summary>Numeric headers in source column order (subset of <see cref="Headers"/>).</summary>
        public List<string> NumericHeaders = new List<string>();

        /// <summary>
        /// Exact, case-sensitive lookup of a numeric column. Returns false for text columns,
        /// unknown headers and null input. The returned array is the live table array.
        /// </summary>
        public bool TryGetColumn(string header, out double[] values)
        {
            values = null;
            if (header == null || Columns == null)
            {
                return false;
            }

            double[] column;
            if (!Columns.TryGetValue(header, out column) || column == null)
            {
                return false;
            }

            values = column;
            return true;
        }
    }

    /// <summary>
    /// Tolerant CSV reader for telemetry logs.
    /// Supported syntax: comma-separated fields, quoted fields (including embedded commas,
    /// newlines and doubled quotes), CRLF/LF/CR line endings, UTF-8 BOM, blank lines.
    /// </summary>
    internal static class TelemetryCsv
    {
        private const string GeneratedHeaderPrefix = "Column";

        /// <summary>
        /// Parse telemetry CSV text into a <see cref="TelemetryTable"/>.
        /// <para>
        /// Rules:
        /// - The first non-empty record is a header row unless every one of its non-empty
        ///   cells parses as a finite invariant-culture number. A numeric first row is kept
        ///   as data and columns are named "Column1".."ColumnN".
        /// - Whitespace around every field is trimmed, including quoted fields.
        /// - Entirely empty lines/records are ignored.
        /// - A column is numeric when at least half of its non-empty cells are valid finite
        ///   invariant-culture doubles. In numeric columns, empty or invalid cells become 0.0.
        /// - Data rows may be shorter (missing cells = 0.0); extra non-empty cells extend the
        ///   table with generated "ColumnN" names so no values are silently dropped.
        /// - Text-only columns remain in <see cref="TelemetryTable.Headers"/> but are omitted
        ///   from <see cref="TelemetryTable.Columns"/> and <see cref="TelemetryTable.NumericHeaders"/>.
        /// </para>
        /// Returns null when the input is empty, has no data rows, or has no numeric columns.
        /// Never throws on malformed input. Decimal commas are not supported (comma is the delimiter).
        /// </summary>
        public static TelemetryTable Parse(string text)
        {
            try
            {
                if (text == null)
                {
                    return null;
                }

                // Strip a UTF-8 BOM if the text was read with the preamble preserved.
                if (text.Length > 0 && text[0] == '\uFEFF')
                {
                    text = text.Substring(1);
                }

                if (text.Trim().Length == 0)
                {
                    return null;
                }

                List<List<string>> records = ReadRecords(text);
                List<List<string>> rows = new List<List<string>>();
                for (int i = 0; i < records.Count; i++)
                {
                    if (!IsBlankRecord(records[i]))
                    {
                        rows.Add(records[i]);
                    }
                }

                if (rows.Count == 0)
                {
                    return null;
                }

                bool firstRowIsData = IsAllNumeric(rows[0]);
                List<string> rawHeaders = firstRowIsData ? null : rows[0];
                int dataStart = firstRowIsData ? 0 : 1;
                int dataRowCount = rows.Count - dataStart;
                if (dataRowCount <= 0)
                {
                    return null;
                }

                // Column count is the highest column that actually carries content either in
                // the header or in a data cell. This drops accidental trailing commas while
                // still preserving extra data columns that have no header.
                int columnCount = 0;
                if (!firstRowIsData && rawHeaders != null)
                {
                    for (int c = 0; c < rawHeaders.Count; c++)
                    {
                        if (!string.IsNullOrEmpty(rawHeaders[c]))
                        {
                            columnCount = c + 1;
                        }
                    }
                }

                for (int r = dataStart; r < rows.Count; r++)
                {
                    List<string> row = rows[r];
                    for (int c = 0; c < row.Count; c++)
                    {
                        if (!string.IsNullOrEmpty(row[c]) && c + 1 > columnCount)
                        {
                            columnCount = c + 1;
                        }
                    }
                }

                if (columnCount <= 0)
                {
                    return null;
                }

                List<string> headers = BuildHeaders(rawHeaders, firstRowIsData, columnCount);

                // A column is numeric when at least half of its non-empty cells are finite numbers.
                List<int> numericColumns = new List<int>();
                for (int c = 0; c < columnCount; c++)
                {
                    int nonEmpty = 0;
                    int valid = 0;
                    for (int r = 0; r < dataRowCount; r++)
                    {
                        string cell = GetCell(rows[dataStart + r], c);
                        if (cell.Length == 0)
                        {
                            continue;
                        }

                        nonEmpty++;
                        double parsed;
                        if (TryParseFinite(cell, out parsed))
                        {
                            valid++;
                        }
                    }

                    // valid >= ceil(nonEmpty / 2) is the overflow-safe form of valid * 2 >= nonEmpty.
                    if (nonEmpty > 0 && valid >= (nonEmpty + 1) / 2)
                    {
                        numericColumns.Add(c);
                    }
                }

                if (numericColumns.Count == 0)
                {
                    return null;
                }

                TelemetryTable table = new TelemetryTable();
                table.Headers = headers;
                table.RowCount = dataRowCount;
                for (int i = 0; i < numericColumns.Count; i++)
                {
                    int c = numericColumns[i];
                    double[] values = new double[dataRowCount];
                    for (int r = 0; r < dataRowCount; r++)
                    {
                        string cell = GetCell(rows[dataStart + r], c);
                        double parsed;
                        if (cell.Length > 0 && TryParseFinite(cell, out parsed))
                        {
                            values[r] = parsed;
                        }
                    }

                    string header = headers[c];
                    table.Columns[header] = values;
                    table.NumericHeaders.Add(header);
                }

                return table;
            }
            catch (Exception)
            {
                // Malformed input must never escape as an exception.
                return null;
            }
        }

        /// <summary>
        /// Split CSV text into records of trimmed fields. The state machine accepts quoted
        /// fields containing commas and line breaks, doubled quotes inside quotes, and
        /// unclosed quotes at end of input without throwing.
        /// </summary>
        private static List<List<string>> ReadRecords(string text)
        {
            List<List<string>> records = new List<List<string>>();
            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            bool inQuotes = false;
            int i = 0;
            int length = text.Length;

            while (i < length)
            {
                char c = text[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < length && text[i + 1] == '"')
                        {
                            // Doubled quote inside a quoted field -> one literal quote.
                            field.Append('"');
                            i += 2;
                            continue;
                        }

                        inQuotes = false;
                        i++;
                        continue;
                    }

                    // Commas, CR and LF inside quotes are literal field content.
                    field.Append(c);
                    i++;
                    continue;
                }

                if (c == '"' && IsWhitespaceOnly(field))
                {
                    // A quote starts a quoted field only when it is the first non-whitespace
                    // character of the field; leading whitespace is dropped.
                    field.Length = 0;
                    inQuotes = true;
                    i++;
                    continue;
                }

                if (c == ',')
                {
                    fields.Add(field.ToString().Trim());
                    field.Length = 0;
                    i++;
                    continue;
                }

                if (c == '\r' || c == '\n')
                {
                    fields.Add(field.ToString().Trim());
                    field.Length = 0;
                    records.Add(fields);
                    fields = new List<string>();
                    if (c == '\r' && i + 1 < length && text[i + 1] == '\n')
                    {
                        i += 2;
                    }
                    else
                    {
                        i++;
                    }

                    continue;
                }

                field.Append(c);
                i++;
            }

            // Flush the final record only when the input did not end on a line break and
            // actually contained something since the last line break.
            if (inQuotes || field.Length > 0 || fields.Count > 0)
            {
                fields.Add(field.ToString().Trim());
                records.Add(fields);
            }

            return records;
        }

        private static bool IsWhitespaceOnly(StringBuilder builder)
        {
            for (int i = 0; i < builder.Length; i++)
            {
                if (!char.IsWhiteSpace(builder[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsBlankRecord(List<string> record)
        {
            if (record == null || record.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < record.Count; i++)
            {
                if (!string.IsNullOrEmpty(record[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsAllNumeric(List<string> record)
        {
            if (record == null || record.Count == 0)
            {
                return false;
            }

            bool sawValue = false;
            for (int i = 0; i < record.Count; i++)
            {
                string cell = record[i];
                if (cell == null || cell.Length == 0)
                {
                    continue;
                }

                double parsed;
                if (!TryParseFinite(cell, out parsed))
                {
                    return false;
                }

                sawValue = true;
            }

            return sawValue;
        }

        private static string GetCell(List<string> row, int index)
        {
            if (row == null || index < 0 || index >= row.Count)
            {
                return string.Empty;
            }

            return row[index] ?? string.Empty;
        }

        private static List<string> BuildHeaders(List<string> rawHeaders, bool firstRowIsData, int columnCount)
        {
            List<string> headers = new List<string>();
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);

            for (int c = 0; c < columnCount; c++)
            {
                string candidate = null;
                if (!firstRowIsData && rawHeaders != null && c < rawHeaders.Count)
                {
                    candidate = rawHeaders[c];
                }

                if (candidate != null)
                {
                    candidate = candidate.Trim();
                }

                if (string.IsNullOrEmpty(candidate))
                {
                    candidate = GeneratedHeaderPrefix + (c + 1).ToString(CultureInfo.InvariantCulture);
                }

                string unique = candidate;
                int suffix = 2;
                while (used.Contains(unique))
                {
                    unique = candidate + "_" + suffix.ToString(CultureInfo.InvariantCulture);
                    suffix++;
                }

                used.Add(unique);
                headers.Add(unique);
            }

            return headers;
        }

        /// <summary>Invariant-culture finite double parse. Rejects empty, whitespace, NaN and Infinity.</summary>
        private static bool TryParseFinite(string text, out double value)
        {
            value = 0.0;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            double parsed;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return false;
            }

            if (double.IsNaN(parsed) || double.IsInfinity(parsed))
            {
                return false;
            }

            value = parsed;
            return true;
        }
    }

    /// <summary>Descriptive statistics and a Unicode block sparkline for one numeric column.</summary>
    internal sealed class TelemetryColumnStats
    {
        /// <summary>Column header (unique key in <see cref="TelemetryTable.Columns"/>).</summary>
        public string Header = string.Empty;

        /// <summary>Number of finite samples that contributed to the statistics.</summary>
        public int Count;

        /// <summary>Minimum finite sample value.</summary>
        public double Min;

        /// <summary>Maximum finite sample value.</summary>
        public double Max;

        /// <summary>Arithmetic mean of the finite samples.</summary>
        public double Mean;

        /// <summary>Population standard deviation (divides by Count, not Count - 1).</summary>
        public double StdDev;

        /// <summary>First finite sample in row order.</summary>
        public double First;

        /// <summary>Last finite sample in row order.</summary>
        public double Last;

        /// <summary>
        /// Unicode block sparkline over the finite samples, using U+2581..U+2588.
        /// Empty when fewer than two finite samples exist. Length is min(sample count, sparklineWidth).
        /// </summary>
        public string Sparkline = string.Empty;
    }

    /// <summary>Result of the automatic PID / step-response analysis.</summary>
    internal sealed class PidReport
    {
        /// <summary>True when time/setpoint/actual could be resolved and metrics were computed.</summary>
        public bool Valid;

        /// <summary>
        /// Empty when analysis succeeded without assumptions; otherwise notes about fallbacks.
        /// When <see cref="Valid"/> is false this explains what could not be identified.
        /// </summary>
        public string Message = string.Empty;

        /// <summary>Time span of the analyzed window in seconds (RowCount - 1 when no usable time column).</summary>
        public double Duration;

        /// <summary>Peak overshoot as a percentage of the step size (final setpoint - initial actual).</summary>
        public double OvershootPercent;

        /// <summary>Absolute difference between the mean actual and mean setpoint over the last 10% of samples.</summary>
        public double SteadyStateError;

        /// <summary>Root-mean-square tracking error (actual - setpoint) over all samples.</summary>
        public double Rmse;

        /// <summary>
        /// Elapsed time from the first sample until |actual - setpoint| first stays within
        /// max(2% of |step|, 1e-6). -1 when the signal never settles inside the recording.
        /// </summary>
        public double SettlingTime;

        /// <summary>Dominant non-DC oscillation frequency in Hz (0 when unavailable / negligible).</summary>
        public double DominantFrequency;

        /// <summary>Single-sided peak amplitude of the dominant oscillation in signal units.</summary>
        public double DominantAmplitude;

        /// <summary>Chinese tuning hints. Always non-null; contains at least one generic hint when valid.</summary>
        public List<string> Hints = new List<string>();

        /// <summary>Header of the column used as setpoint (may be a positional fallback).</summary>
        public string SetpointHeader;

        /// <summary>Header of the column used as actual/measured value (may be a positional fallback).</summary>
        public string ActualHeader;

        /// <summary>Header of the control column when one was detected; otherwise null.</summary>
        public string ControlHeader;

        /// <summary>Header of the time column when one was detected and usable; otherwise null.</summary>
        public string TimeHeader;
    }

    /// <summary>
    /// Pure telemetry column statistics and PID / step-response analysis helpers.
    /// No UnityEngine, no I/O, no external dependencies; safe to call from editor UI code.
    /// </summary>
    internal static class TelemetryAnalysis
    {
        private const int DefaultSparklineWidth = 48;
        private const int MaxDftSamples = 1024;
        private const int MinDftSamples = 8;
        private const int DftRefineSteps = 32;
        private const int MaxPositionalScan = 4;
        private const double StepEpsilon = 1e-9;
        private const double SettlingBandFloor = 1e-6;
        private const double OscillationMinFrequency = 0.2;
        private const double OscillationMinRelativeAmplitude = 0.02;
        private const double DftAmplitudeFloor = 1e-12;
        private const double OvershootHintPercent = 10.0;
        private const double SteadyStateHintFraction = 0.02;
        private const double RmseHintFraction = 0.10;
        private const double LongSettlingDurationFraction = 0.5;
        private const string SparklineBlocks = "\u2581\u2582\u2583\u2584\u2585\u2586\u2587\u2588";
        private const char FlatSparklineBlock = '\u2584';

        // Header aliases are stored in canonical form: lower-case, bracket/unit groups removed,
        // all other punctuation and whitespace removed. See NormalizeHeader.
        // Within each role the first matching alias wins, so specific names are listed first.
        private static readonly string[] TimeAliases =
        {
            "t", "time", "times", "ts", "timestamp", "timestamps", "tstamp",
            "elapsed", "elapsedtime", "simtime", "missiontime", "seconds"
        };

        private static readonly string[] SetpointAliases =
        {
            "setpoint", "setpointalt", "setpointaltitude", "setpointvalue",
            "target", "targetalt", "targetaltitude", "targetvalue",
            "sp", "spalt", "desired", "desiredalt", "desiredaltitude", "desiredvalue",
            "reference", "referencealt", "referencealtitude", "ref"
        };

        private static readonly string[] ActualAliases =
        {
            "actual", "actualalt", "actualaltitude", "actualvalue",
            "measured", "measuredalt", "measuredaltitude", "measuredvalue",
            "value", "y", "altitude", "alt", "pv", "processvalue", "processvariable", "response"
        };

        private static readonly string[] ControlAliases =
        {
            "control", "controlsignal", "controlinput", "controloutput",
            "output", "outputvalue", "pidoutput", "u",
            "throttle", "throttlecmd", "throttlecommand",
            "input", "inputvalue", "ctrl", "ctl", "actuator"
        };

        // ----------------------------------------------------------------------------------
        // Column statistics
        // ----------------------------------------------------------------------------------

        /// <summary>
        /// Compute descriptive statistics and a block sparkline for every numeric column.
        /// <para>
        /// - Population standard deviation (divides by sample count).
        /// - Non-finite values in manually built tables are ignored.
        /// - Sparkline: U+2581..U+2588 over the column's finite samples. Below two samples it is
        ///   empty. When the column has more finite samples than sparklineWidth, samples are
        ///   averaged into sparklineWidth buckets. When it has no variation every glyph is U+2584.
        /// - sparklineWidth &lt;= 0 falls back to the default width of 48.
        /// </para>
        /// Never throws; returns an empty list for null/empty tables.
        /// </summary>
        public static List<TelemetryColumnStats> AnalyzeColumns(TelemetryTable table, int sparklineWidth = 48)
        {
            List<TelemetryColumnStats> result = new List<TelemetryColumnStats>();

            try
            {
                if (table == null)
                {
                    return result;
                }

                List<string> headers = new List<string>();
                HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
                if (table.NumericHeaders != null)
                {
                    for (int i = 0; i < table.NumericHeaders.Count; i++)
                    {
                        string header = table.NumericHeaders[i];
                        if (string.IsNullOrEmpty(header) || seen.Contains(header))
                        {
                            continue;
                        }

                        seen.Add(header);
                        headers.Add(header);
                    }
                }

                // Tolerate a hand-built table that only populated Columns.
                if (headers.Count == 0 && table.Columns != null)
                {
                    foreach (KeyValuePair<string, double[]> pair in table.Columns)
                    {
                        if (string.IsNullOrEmpty(pair.Key) || seen.Contains(pair.Key))
                        {
                            continue;
                        }

                        seen.Add(pair.Key);
                        headers.Add(pair.Key);
                    }
                }

                int width = sparklineWidth <= 0 ? DefaultSparklineWidth : sparklineWidth;
                for (int i = 0; i < headers.Count; i++)
                {
                    string header = headers[i];
                    double[] values = null;
                    try
                    {
                        table.TryGetColumn(header, out values);
                    }
                    catch (Exception)
                    {
                        values = null;
                    }

                    TelemetryColumnStats stats;
                    try
                    {
                        stats = BuildColumnStats(header, values, width);
                    }
                    catch (Exception)
                    {
                        stats = new TelemetryColumnStats();
                        stats.Header = header ?? string.Empty;
                        stats.Sparkline = string.Empty;
                    }

                    result.Add(stats);
                }
            }
            catch (Exception)
            {
                // Analysis must never throw into the editor UI.
            }

            return result;
        }

        private static TelemetryColumnStats BuildColumnStats(string header, double[] values, int width)
        {
            TelemetryColumnStats stats = new TelemetryColumnStats();
            stats.Header = header ?? string.Empty;
            stats.Sparkline = string.Empty;
            if (values == null || values.Length == 0)
            {
                return stats;
            }

            double min = double.MaxValue;
            double max = double.MinValue;
            double maxAbs = 0.0;
            double first = 0.0;
            double last = 0.0;
            bool hasFirst = false;
            int count = 0;

            for (int i = 0; i < values.Length; i++)
            {
                double value = values[i];
                if (!IsFinite(value))
                {
                    continue;
                }

                if (!hasFirst)
                {
                    first = value;
                    hasFirst = true;
                }

                last = value;
                if (value < min)
                {
                    min = value;
                }

                if (value > max)
                {
                    max = value;
                }

                double abs = Math.Abs(value);
                if (abs > maxAbs)
                {
                    maxAbs = abs;
                }

                count++;
            }

            if (count == 0)
            {
                return stats;
            }

            stats.Count = count;
            stats.Min = min;
            stats.Max = max;
            stats.First = first;
            stats.Last = last;

            // Mean and standard deviation are computed on values normalized by the largest
            // absolute value. That keeps them finite for extreme inputs such as +/-1e308.
            double mean = 0.0;
            double stdDev = 0.0;
            if (maxAbs > 0.0)
            {
                double meanNorm = MeanNormalized(values, maxAbs);
                mean = meanNorm * maxAbs;

                double maxDiffNorm = 0.0;
                for (int i = 0; i < values.Length; i++)
                {
                    double value = values[i];
                    if (!IsFinite(value))
                    {
                        continue;
                    }

                    double diff = value / maxAbs - meanNorm;
                    double absDiff = Math.Abs(diff);
                    if (absDiff > maxDiffNorm)
                    {
                        maxDiffNorm = absDiff;
                    }
                }

                if (maxDiffNorm > 0.0)
                {
                    double sumSq = 0.0;
                    for (int i = 0; i < values.Length; i++)
                    {
                        double value = values[i];
                        if (!IsFinite(value))
                        {
                            continue;
                        }

                        double diff = (value / maxAbs - meanNorm) / maxDiffNorm;
                        sumSq += diff * diff;
                    }

                    double stdNorm = maxDiffNorm * Math.Sqrt(sumSq / count);
                    stdDev = stdNorm * maxAbs;
                }
            }

            if (!IsFinite(mean))
            {
                mean = 0.0;
            }

            if (!IsFinite(stdDev))
            {
                stdDev = 0.0;
            }

            stats.Mean = mean;
            stats.StdDev = stdDev;
            stats.Sparkline = BuildSparkline(values, count, min, max, width);
            return stats;
        }

        private static double MeanNormalized(double[] values, double maxAbs)
        {
            double sum = 0.0;
            int count = 0;
            for (int i = 0; i < values.Length; i++)
            {
                double value = values[i];
                if (!IsFinite(value))
                {
                    continue;
                }

                sum += value / maxAbs;
                count++;
            }

            if (count == 0)
            {
                return 0.0;
            }

            return sum / count;
        }

        private static string BuildSparkline(double[] values, int finiteCount, double min, double max, int width)
        {
            if (values == null || finiteCount < 2)
            {
                return string.Empty;
            }

            int maxWidth = width <= 0 ? DefaultSparklineWidth : width;
            int outputLength = finiteCount < maxWidth ? finiteCount : maxWidth;
            if (outputLength <= 0)
            {
                return string.Empty;
            }

            // A constant column has no meaningful min/max mapping; draw a flat mid-level line.
            if (!(max > min))
            {
                return new string(FlatSparklineBlock, outputLength);
            }

            double[] ratios = new double[finiteCount];
            int index = 0;
            for (int i = 0; i < values.Length && index < finiteCount; i++)
            {
                double value = values[i];
                if (!IsFinite(value))
                {
                    continue;
                }

                ratios[index] = NormalizeRatio(value, min, max);
                index++;
            }

            StringBuilder builder = new StringBuilder(outputLength);
            if (finiteCount <= maxWidth)
            {
                for (int i = 0; i < finiteCount; i++)
                {
                    builder.Append(BlockForRatio(ratios[i]));
                }
            }
            else
            {
                // Average normalized ratios per bucket so spikes are not dropped by sampling.
                for (int k = 0; k < outputLength; k++)
                {
                    long start = (long)k * finiteCount / outputLength;
                    long end = (long)(k + 1) * finiteCount / outputLength;
                    if (end <= start)
                    {
                        end = start + 1;
                    }

                    if (end > finiteCount)
                    {
                        end = finiteCount;
                    }

                    double sum = 0.0;
                    int bucketCount = 0;
                    for (long j = start; j < end; j++)
                    {
                        sum += ratios[j];
                        bucketCount++;
                    }

                    builder.Append(BlockForRatio(bucketCount > 0 ? sum / bucketCount : 0.0));
                }
            }

            return builder.ToString();
        }

        private static double NormalizeRatio(double value, double min, double max)
        {
            if (!(max > min))
            {
                return 0.5;
            }

            double span = max - min;
            double ratio;
            if (IsFinite(span) && span > 0.0)
            {
                ratio = (value - min) / span;
            }
            else
            {
                // max - min overflowed (e.g. -1e308..1e308); halve values before subtracting.
                double scaledMin = min * 0.5;
                double scaledMax = max * 0.5;
                double scaledSpan = scaledMax - scaledMin;
                if (!(scaledSpan > 0.0) || !IsFinite(scaledSpan))
                {
                    return 0.5;
                }

                ratio = (value * 0.5 - scaledMin) / scaledSpan;
            }

            if (double.IsNaN(ratio))
            {
                return 0.0;
            }

            if (ratio < 0.0)
            {
                ratio = 0.0;
            }

            if (ratio > 1.0)
            {
                ratio = 1.0;
            }

            return ratio;
        }

        private static char BlockForRatio(double ratio)
        {
            if (double.IsNaN(ratio))
            {
                ratio = 0.0;
            }

            if (ratio < 0.0)
            {
                ratio = 0.0;
            }

            if (ratio > 1.0)
            {
                ratio = 1.0;
            }

            int level = (int)Math.Floor(ratio * 7.0 + 0.5);
            if (level < 0)
            {
                level = 0;
            }

            if (level > 7)
            {
                level = 7;
            }

            return SparklineBlocks[level];
        }

        // ----------------------------------------------------------------------------------
        // PID / step response analysis
        // ----------------------------------------------------------------------------------

        /// <summary>
        /// Auto-detect time/setpoint/actual/control columns and compute step-response metrics.
        /// <para>
        /// Column detection (case-insensitive, trimmed; unit groups such as "(s)" or "[m]" are
        /// stripped before matching):
        /// - time:      t, time, time_s, timestamp (+ elapsed/sim time variants)
        /// - setpoint:  setpoint, target, sp, setpoint_alt, target_alt, desired (+ variants)
        /// - actual:    actual, measured, value, y, altitude, alt, actual_alt (+ variants)
        /// - control:   control, output, u, throttle, input (+ variants)
        /// If setpoint or actual is missing, the first unused numeric column among the first
        /// four numeric columns is used. If no usable time column exists, sample index is used
        /// as time (1 s per row) and Duration = RowCount - 1. Missing setpoint/actual or fewer
        /// than two numeric columns yields Valid=false with a Chinese explanation in Message.
        /// </para>
        /// <para>
        /// Metric definitions (all computed on rows sorted by time when a time column is used):
        /// - step = final setpoint - initial actual; step near zero disables overshoot (0%).
        /// - OvershootPercent = peak excursion beyond final setpoint / |step| * 100.
        /// - SteadyStateError = |mean(actual tail) - mean(setpoint tail)|, tail = last max(1, n/10) rows.
        /// - Rmse = sqrt(mean((actual - setpoint)^2)) over all rows.
        /// - SettlingTime = elapsed time from the first row to the first sample from which
        ///   |actual - setpoint| <= max(2% of |step|, 1e-6) holds for all remaining samples;
        ///   -1 when it never holds through the end. Elapsed (not absolute timestamp) is reported.
        /// - Dominant oscillation: DFT of the last up to 1024 error samples minus their mean,
        ///   sampled uniformly at the median positive time step, DC bin ignored, requires at
        ///   least 8 samples. The coarse bin peak is refined on a local fine frequency grid;
        ///   DominantAmplitude is the single-sided peak amplitude in signal units.
        /// </para>
        /// <para>
        /// Hints are Chinese, non-null, and always include a generic hint when valid.
        /// The oscillation hint requires frequency &gt; 0.2 Hz, a significant amplitude, and at
        /// least two sign changes in the mean-removed error, so a one-sided step transient is
        /// not reported as an oscillation just because its DFT peak lies above 0.2 Hz.
        /// </para>
        /// Never throws on null, short or malformed tables; metrics are finite (0 when unavailable).
        /// </summary>
        public static PidReport AnalyzePid(TelemetryTable table)
        {
            PidReport report = new PidReport();

            try
            {
                if (table == null)
                {
                    report.Message = L.T("遥测数据为空，无法分析 PID 响应。请先导入有效的遥测 CSV。", "No telemetry. Import a CSV file before analyzing PID response.");
                    return report;
                }

                List<string> numericHeaders = GetNumericHeaders(table);
                if (numericHeaders.Count < 2)
                {
                    report.Message = L.T("可用数值列不足（至少需要 2 列数值数据），无法识别设定值/实际值。当前数值列：", "At least two numeric columns are needed. Available columns: ")
                        + DescribeHeaders(numericHeaders) + L.T("。", ".");
                    return report;
                }

                // Resolve roles. A column is never assigned to two roles.
                List<string> assigned = new List<string>();
                string timeHeader = FindAliasColumn(numericHeaders, TimeAliases, assigned);
                if (timeHeader != null)
                {
                    assigned.Add(timeHeader);
                }

                string setpointHeader = FindAliasColumn(numericHeaders, SetpointAliases, assigned);
                if (setpointHeader != null)
                {
                    assigned.Add(setpointHeader);
                }

                string actualHeader = FindAliasColumn(numericHeaders, ActualAliases, assigned);
                if (actualHeader != null)
                {
                    assigned.Add(actualHeader);
                }

                string controlHeader = FindAliasColumn(numericHeaders, ControlAliases, assigned);
                if (controlHeader != null)
                {
                    assigned.Add(controlHeader);
                }

                bool setpointFallback = false;
                bool actualFallback = false;

                // Positional fallback: first unused numeric columns among the first four.
                if (setpointHeader == null)
                {
                    setpointHeader = FindPositionalColumn(numericHeaders, assigned, MaxPositionalScan);
                    if (setpointHeader != null)
                    {
                        assigned.Add(setpointHeader);
                        setpointFallback = true;
                    }
                }

                if (actualHeader == null)
                {
                    actualHeader = FindPositionalColumn(numericHeaders, assigned, MaxPositionalScan);
                    if (actualHeader != null)
                    {
                        assigned.Add(actualHeader);
                        actualFallback = true;
                    }
                }

                report.SetpointHeader = setpointHeader;
                report.ActualHeader = actualHeader;
                report.ControlHeader = controlHeader;
                report.TimeHeader = timeHeader;

                if (setpointHeader == null || actualHeader == null)
                {
                    string missing;
                    if (setpointHeader == null && actualHeader == null)
                    {
                        missing = L.T("设定值列和实际值列", "setpoint and actual columns");
                    }
                    else if (setpointHeader == null)
                    {
                        missing = L.T("设定值列", "setpoint column");
                    }
                    else
                    {
                        missing = L.T("实际值列", "actual column");
                    }

                    report.Message = L.T("无法识别", "Cannot identify ") + missing
                        + L.T("。请确认 CSV 至少包含两列数值数据，并使用 setpoint/target/sp/desired 与 ", ". Use at least two numeric columns named setpoint/target/sp/desired and ")
                        + L.T("actual/measured/value/altitude 等列名；自动回退只检查前 4 个数值列。", "actual/measured/value/altitude. Fallback checks only the first four numeric columns.")
                        + L.T("当前数值列：", "Numeric columns: ") + DescribeHeaders(numericHeaders) + L.T("。", ".");
                    return report;
                }

                double[] setpointValues;
                double[] actualValues;
                if (!table.TryGetColumn(setpointHeader, out setpointValues) || setpointValues == null
                    || !table.TryGetColumn(actualHeader, out actualValues) || actualValues == null)
                {
                    report.Message = L.T("已识别设定值/实际值列，但读取列数据失败，请检查遥测表内容。", "Failed to read setpoint or actual data. Check the telemetry table.");
                    return report;
                }

                double[] timeValues = null;
                if (timeHeader != null)
                {
                    table.TryGetColumn(timeHeader, out timeValues);
                }

                int n = Math.Min(setpointValues.Length, actualValues.Length);
                if (n <= 0)
                {
                    report.Message = L.T("设定值/实际值列没有可用的数据行，无法分析 PID 响应。", "No usable setpoint or actual samples.");
                    return report;
                }

                double[] workingTime = new double[n];
                double[] workingSetpoint = new double[n];
                double[] workingActual = new double[n];
                double duration = 0.0;
                bool usingRealTime = false;
                string effectiveTimeHeader = null;

                if (timeHeader != null && timeValues != null && timeValues.Length >= n)
                {
                    bool allFinite = true;
                    for (int i = 0; i < n; i++)
                    {
                        if (!IsFinite(timeValues[i]))
                        {
                            allFinite = false;
                            break;
                        }
                    }

                    if (allFinite)
                    {
                        // Sort a stable index order by time. Never mutate the caller's arrays.
                        List<int> order = new List<int>(n);
                        for (int i = 0; i < n; i++)
                        {
                            order.Add(i);
                        }

                        order.Sort((left, right) =>
                        {
                            int comparison = timeValues[left].CompareTo(timeValues[right]);
                            return comparison != 0 ? comparison : left.CompareTo(right);
                        });

                        double span = timeValues[order[n - 1]] - timeValues[order[0]];
                        if (IsFinite(span) && (span > 0.0 || n == 1))
                        {
                            for (int i = 0; i < n; i++)
                            {
                                int source = order[i];
                                workingTime[i] = timeValues[source];
                                workingSetpoint[i] = setpointValues[source];
                                workingActual[i] = actualValues[source];
                            }

                            duration = span;
                            usingRealTime = true;
                            effectiveTimeHeader = timeHeader;
                        }
                    }
                }

                List<string> notes = new List<string>();
                if (!usingRealTime)
                {
                    for (int i = 0; i < n; i++)
                    {
                        workingTime[i] = i;
                        workingSetpoint[i] = setpointValues[i];
                        workingActual[i] = actualValues[i];
                    }

                    duration = n - 1;
                    effectiveTimeHeader = null;

                    if (timeHeader == null)
                    {
                        notes.Add(L.T("未检测到时间列（t/time/time_s/timestamp），已按行索引（步长 1）计算时长与调节时间。", "No time column (t/time/time_s/timestamp). Using row numbers with step 1 for timing."));
                    }
                    else if (timeValues == null || timeValues.Length < n)
                    {
                        notes.Add(L.T("时间列 \"", "Time column \"") + timeHeader + L.T("\" 长度不足，已按行索引（步长 1）计算时长与调节时间。", "\" is too short. Using row numbers with step 1."));
                    }
                    else
                    {
                        notes.Add(L.T("时间列 \"", "Time column \"") + timeHeader + L.T("\" 无有效正时间跨度，已按行索引（步长 1）计算时长与调节时间。", "\" has no positive time range. Using row numbers with step 1."));
                    }
                }

                if (setpointFallback)
                {
                    notes.Add(L.T("未检测到设定值列，已使用数值列 \"", "Missing setpoint. Using \"") + setpointHeader + L.T("\" 作为设定值。", "\" for the setpoint."));
                }

                if (actualFallback)
                {
                    notes.Add(L.T("未检测到实际值列，已使用数值列 \"", "Missing actual value. Using \"") + actualHeader + L.T("\" 作为实际值。", "\" for the actual value."));
                }

                report.TimeHeader = effectiveTimeHeader;

                // ---- Basic signal quantities -------------------------------------------------
                double finalSetpoint = workingSetpoint[n - 1];
                double initialActual = workingActual[0];
                double step = finalSetpoint - initialActual;
                if (!IsFinite(step))
                {
                    step = 0.0;
                }

                double absStep = Math.Abs(step);
                bool hasStep = absStep > StepEpsilon;

                // ---- Overshoot ---------------------------------------------------------------
                double overshootPercent = 0.0;
                if (hasStep)
                {
                    double peak = workingActual[0];
                    for (int i = 1; i < n; i++)
                    {
                        double value = workingActual[i];
                        if (!IsFinite(value))
                        {
                            continue;
                        }

                        if (step > 0.0)
                        {
                            if (value > peak)
                            {
                                peak = value;
                            }
                        }
                        else
                        {
                            if (value < peak)
                            {
                                peak = value;
                            }
                        }
                    }

                    double overshootAmount = step > 0.0 ? peak - finalSetpoint : finalSetpoint - peak;
                    if (overshootAmount > 0.0)
                    {
                        double percent = overshootAmount / absStep * 100.0;
                        if (IsFinite(percent) && percent > 0.0)
                        {
                            overshootPercent = percent;
                        }
                    }
                }

                // ---- Steady-state error (last 10%, at least one sample) ----------------------
                int tailCount = Math.Max(1, n / 10);
                int tailStart = n - tailCount;
                double meanActualTail = Mean(workingActual, tailStart, tailCount);
                double meanSetpointTail = Mean(workingSetpoint, tailStart, tailCount);
                double steadyStateError = Math.Abs(meanActualTail - meanSetpointTail);
                if (!IsFinite(steadyStateError))
                {
                    steadyStateError = 0.0;
                }

                // ---- RMSE --------------------------------------------------------------------
                double rmse = ComputeRmse(workingActual, workingSetpoint, n);

                // ---- Settling time -----------------------------------------------------------
                double settlingTolerance = 0.02 * absStep;
                if (settlingTolerance < SettlingBandFloor)
                {
                    settlingTolerance = SettlingBandFloor;
                }

                int lastViolation = -1;
                for (int i = n - 1; i >= 0; i--)
                {
                    double error = Math.Abs(workingActual[i] - workingSetpoint[i]);
                    if (error > settlingTolerance)
                    {
                        lastViolation = i;
                        break;
                    }
                }

                double settlingTime;
                if (lastViolation < 0)
                {
                    // Already inside the band at the first sample.
                    settlingTime = 0.0;
                }
                else if (lastViolation >= n - 1)
                {
                    settlingTime = -1.0;
                }
                else
                {
                    int settleIndex = lastViolation + 1;
                    settlingTime = workingTime[settleIndex] - workingTime[0];
                    if (!IsFinite(settlingTime) || settlingTime < 0.0)
                    {
                        settlingTime = -1.0;
                    }
                }

                // ---- Dominant oscillation frequency / amplitude --------------------------------
                double dominantFrequency;
                double dominantAmplitude;
                int oscillationSignChanges;
                ComputeDominantOscillation(
                    workingActual, workingSetpoint, workingTime, n,
                    out dominantFrequency, out dominantAmplitude, out oscillationSignChanges);

                // ---- Assemble sanitized metrics ------------------------------------------------
                report.Duration = SanitizeNonNegative(duration);
                report.OvershootPercent = SanitizeNonNegative(overshootPercent);
                report.SteadyStateError = SanitizeNonNegative(steadyStateError);
                report.Rmse = SanitizeNonNegative(rmse);
                report.SettlingTime = IsFinite(settlingTime) ? settlingTime : -1.0;
                report.DominantFrequency = SanitizeNonNegative(dominantFrequency);
                report.DominantAmplitude = SanitizeNonNegative(dominantAmplitude);
                report.Valid = true;

                // ---- Hints (Chinese) ------------------------------------------------------------
                List<string> hints = new List<string>();

                if (report.OvershootPercent > OvershootHintPercent)
                {
                    hints.Add(L.T("超调偏大，尝试降低 Kp 或增大 Kd", "High overshoot. Reduce Kp or increase Kd"));
                }

                if (report.SettlingTime < 0.0
                    || (report.Duration > 0.0 && report.SettlingTime > LongSettlingDurationFraction * report.Duration))
                {
                    hints.Add(L.T("收敛偏慢，尝试增大 Kp 或减小 Ki", "Slow convergence. Increase Kp or reduce Ki"));
                }

                double setpointScale = Math.Max(absStep, Math.Abs(finalSetpoint));
                if (setpointScale > StepEpsilon && report.SteadyStateError > SteadyStateHintFraction * setpointScale)
                {
                    hints.Add(L.T("稳态误差偏大，尝试增大 Ki", "Large steady-state error. Increase Ki"));
                }

                double maxAbsActual = MaxAbs(workingActual, n);
                double maxAbsSetpoint = MaxAbs(workingSetpoint, n);
                double oscillationScale = Math.Max(setpointScale, Math.Max(maxAbsActual, maxAbsSetpoint));
                double oscillationThreshold = Math.Max(1e-9, OscillationMinRelativeAmplitude * oscillationScale);
                if (report.DominantFrequency > OscillationMinFrequency
                    && report.DominantAmplitude > oscillationThreshold
                    && oscillationSignChanges >= 2)
                {
                    hints.Add(L.T("存在明显振荡（约 ", "Oscillation near ") + FormatMetric(report.DominantFrequency)
                        + L.T(" Hz），尝试降低 Kp 或增大 Kd", " Hz. Reduce Kp or increase Kd"));
                }

                double rmseScale = Math.Max(setpointScale, Math.Max(maxAbsActual, maxAbsSetpoint));
                if (rmseScale > StepEpsilon && report.Rmse > RmseHintFraction * rmseScale)
                {
                    hints.Add(L.T("跟踪误差偏大，尝试增大 Kp 或 Ki", "Large tracking error. Increase Kp or Ki"));
                }

                // Always keep a generic hint so a valid report never has an empty hint list.
                hints.Add(L.T("以上为自动分析结果，请结合实际响应继续微调 PID 参数。", "Check the measured response before tuning PID further."));
                report.Hints = hints;

                if (notes.Count > 0)
                {
                    report.Message = string.Join(" ", notes.ToArray());
                }
                else
                {
                    report.Message = string.Empty;
                }

                return report;
            }
            catch (Exception)
            {
                // Safety net for hand-built or unexpectedly shaped tables.
                PidReport fallbackReport = new PidReport();
                fallbackReport.Valid = false;
                fallbackReport.Message = L.T("PID 分析失败，请检查遥测数据格式与数值有效性。", "PID analysis failed. Check telemetry format and values.");
                fallbackReport.Hints = new List<string>();
                return fallbackReport;
            }
        }

        // ----------------------------------------------------------------------------------
        // PID helpers
        // ----------------------------------------------------------------------------------

        /// <summary>Numeric headers whose arrays exist and are non-empty, in declared order.</summary>
        private static List<string> GetNumericHeaders(TelemetryTable table)
        {
            List<string> headers = new List<string>();
            if (table == null)
            {
                return headers;
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            if (table.NumericHeaders != null)
            {
                for (int i = 0; i < table.NumericHeaders.Count; i++)
                {
                    string header = table.NumericHeaders[i];
                    if (header == null || seen.Contains(header))
                    {
                        continue;
                    }

                    double[] values;
                    if (!table.TryGetColumn(header, out values) || values == null || values.Length == 0)
                    {
                        continue;
                    }

                    seen.Add(header);
                    headers.Add(header);
                }
            }

            // Tolerate a hand-built table that only populated Columns.
            if (headers.Count == 0 && table.Columns != null)
            {
                foreach (KeyValuePair<string, double[]> pair in table.Columns)
                {
                    if (pair.Key == null || pair.Value == null || pair.Value.Length == 0 || seen.Contains(pair.Key))
                    {
                        continue;
                    }

                    seen.Add(pair.Key);
                    headers.Add(pair.Key);
                }
            }

            return headers;
        }

        /// <summary>
        /// Canonical header form for alias matching: trim, lower-case, drop bracket groups
        /// such as "(s)" / "[deg]" and drop all non-alphanumeric characters.
        /// e.g. "Time (s)" -> "time", "Actual_Alt" -> "actualalt", "Set Point" -> "setpoint".
        /// </summary>
        private static string NormalizeHeader(string header)
        {
            if (header == null)
            {
                return string.Empty;
            }

            string trimmed = header.Trim();
            if (trimmed.Length == 0)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(trimmed.Length);
            int bracketDepth = 0;
            for (int i = 0; i < trimmed.Length; i++)
            {
                char c = trimmed[i];
                if (c == '(' || c == '[' || c == '{')
                {
                    bracketDepth++;
                    continue;
                }

                if (bracketDepth > 0)
                {
                    if (c == ')' || c == ']' || c == '}')
                    {
                        bracketDepth--;
                    }

                    continue;
                }

                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// Find the first numeric header matching an alias in alias-priority order.
        /// Aliases are tried in order; headers are scanned in table order for each alias.
        /// </summary>
        private static string FindAliasColumn(List<string> numericHeaders, string[] aliases, List<string> excluded)
        {
            if (numericHeaders == null || aliases == null)
            {
                return null;
            }

            for (int a = 0; a < aliases.Length; a++)
            {
                string alias = aliases[a];
                for (int h = 0; h < numericHeaders.Count; h++)
                {
                    string header = numericHeaders[h];
                    if (header == null)
                    {
                        continue;
                    }

                    if (excluded != null && excluded.Contains(header))
                    {
                        continue;
                    }

                    if (NormalizeHeader(header) == alias)
                    {
                        return header;
                    }
                }
            }

            return null;
        }

        /// <summary>First unused header among the first maxScan numeric columns (table order).</summary>
        private static string FindPositionalColumn(List<string> numericHeaders, List<string> excluded, int maxScan)
        {
            if (numericHeaders == null || maxScan <= 0)
            {
                return null;
            }

            int limit = numericHeaders.Count < maxScan ? numericHeaders.Count : maxScan;
            for (int i = 0; i < limit; i++)
            {
                string header = numericHeaders[i];
                if (header == null)
                {
                    continue;
                }

                if (excluded != null && excluded.Contains(header))
                {
                    continue;
                }

                return header;
            }

            return null;
        }

        private static string DescribeHeaders(List<string> headers)
        {
            if (headers == null || headers.Count == 0)
            {
                return L.T("（无）", "(none)");
            }

            StringBuilder builder = new StringBuilder();
            int limit = headers.Count < 8 ? headers.Count : 8;
            for (int i = 0; i < limit; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append('"').Append(headers[i] ?? string.Empty).Append('"');
            }

            if (headers.Count > limit)
            {
                builder.Append(", ...");
            }

            return builder.ToString();
        }

        /// <summary>Scaled arithmetic mean of a slice; ignores non-finite values.</summary>
        private static double Mean(double[] values, int start, int count)
        {
            if (values == null || count <= 0)
            {
                return 0.0;
            }

            if (start < 0)
            {
                start = 0;
            }

            int end = start + count;
            if (end > values.Length)
            {
                end = values.Length;
            }

            if (end <= start)
            {
                return 0.0;
            }

            double maxAbs = 0.0;
            int used = 0;
            for (int i = start; i < end; i++)
            {
                double value = values[i];
                if (!IsFinite(value))
                {
                    continue;
                }

                used++;
                double abs = Math.Abs(value);
                if (abs > maxAbs)
                {
                    maxAbs = abs;
                }
            }

            if (used == 0 || !(maxAbs > 0.0))
            {
                return 0.0;
            }

            double sumNorm = 0.0;
            for (int i = start; i < end; i++)
            {
                double value = values[i];
                if (!IsFinite(value))
                {
                    continue;
                }

                sumNorm += value / maxAbs;
            }

            double mean = (sumNorm / used) * maxAbs;
            return IsFinite(mean) ? mean : 0.0;
        }

        /// <summary>RMSE over pairs of finite samples, normalized by the largest magnitude to avoid overflow.</summary>
        private static double ComputeRmse(double[] actual, double[] setpoint, int count)
        {
            if (actual == null || setpoint == null || count <= 0)
            {
                return 0.0;
            }

            int end = Math.Min(count, Math.Min(actual.Length, setpoint.Length));
            double scale = 0.0;
            for (int i = 0; i < end; i++)
            {
                double a = actual[i];
                double s = setpoint[i];
                if (IsFinite(a))
                {
                    double abs = Math.Abs(a);
                    if (abs > scale)
                    {
                        scale = abs;
                    }
                }

                if (IsFinite(s))
                {
                    double abs = Math.Abs(s);
                    if (abs > scale)
                    {
                        scale = abs;
                    }
                }
            }

            if (!(scale > 0.0))
            {
                return 0.0;
            }

            double sum = 0.0;
            int used = 0;
            for (int i = 0; i < end; i++)
            {
                double a = actual[i];
                double s = setpoint[i];
                if (!IsFinite(a) || !IsFinite(s))
                {
                    continue;
                }

                double diff = a / scale - s / scale;
                sum += diff * diff;
                used++;
            }

            if (used == 0 || !IsFinite(sum))
            {
                return 0.0;
            }

            double rmse = Math.Sqrt(sum / used) * scale;
            return IsFinite(rmse) ? rmse : 0.0;
        }

        private static double MaxAbs(double[] values, int count)
        {
            if (values == null)
            {
                return 0.0;
            }

            int end = Math.Min(count, values.Length);
            double result = 0.0;
            for (int i = 0; i < end; i++)
            {
                double value = values[i];
                if (!IsFinite(value))
                {
                    continue;
                }

                double abs = Math.Abs(value);
                if (abs > result)
                {
                    result = abs;
                }
            }

            return result;
        }

        /// <summary>
        /// Median of positive finite sample-to-sample intervals; falls back to 1.0.
        /// Time is expected to be sorted ascending.
        /// </summary>
        private static double MedianSampleInterval(double[] time, int count)
        {
            if (time == null || count < 2)
            {
                return 1.0;
            }

            int end = Math.Min(count, time.Length);
            List<double> intervals = new List<double>(Math.Max(0, end - 1));
            for (int i = 1; i < end; i++)
            {
                double interval = time[i] - time[i - 1];
                if (IsFinite(interval) && interval > 0.0)
                {
                    intervals.Add(interval);
                }
            }

            if (intervals.Count == 0)
            {
                return 1.0;
            }

            intervals.Sort();
            int middle = intervals.Count / 2;
            if (intervals.Count % 2 == 1)
            {
                return intervals[middle];
            }

            return 0.5 * (intervals[middle - 1] + intervals[middle]);
        }

        /// <summary>
        /// Dominant non-DC oscillation of the tracking error (actual - setpoint).
        /// Uses the last min(n, 1024) finite error samples, removes their mean, samples
        /// uniformly at the median positive dt, computes a coarse DFT over bins 1..N/2,
        /// refines the winning bin on a local fine frequency grid with parabolic interpolation,
        /// and reports the single-sided peak amplitude. Requires at least 8 samples.
        /// signChanges counts transitions between positive and negative values of the
        /// mean-removed error (zero samples are skipped); hints use it to distinguish an
        /// actual oscillation from a one-sided step transient.
        /// </summary>
        private static void ComputeDominantOscillation(
            double[] actual, double[] setpoint, double[] time, int count,
            out double frequency, out double amplitude, out int signChanges)
        {
            frequency = 0.0;
            amplitude = 0.0;
            signChanges = 0;

            if (actual == null || setpoint == null || time == null || count < MinDftSamples)
            {
                return;
            }

            int windowStart = count > MaxDftSamples ? count - MaxDftSamples : 0;

            int finiteCount = 0;
            for (int i = windowStart; i < count; i++)
            {
                double error = actual[i] - setpoint[i];
                if (IsFinite(error))
                {
                    finiteCount++;
                }
            }

            if (finiteCount < MinDftSamples)
            {
                return;
            }

            double[] signal = new double[finiteCount];
            int write = 0;
            for (int i = windowStart; i < count; i++)
            {
                double error = actual[i] - setpoint[i];
                if (IsFinite(error))
                {
                    signal[write] = error;
                    write++;
                }
            }

            // Remove the DC component so leakage does not dominate the low bins.
            double errorMean = Mean(signal, 0, finiteCount);
            for (int i = 0; i < finiteCount; i++)
            {
                signal[i] -= errorMean;
            }

            // Count positive/negative sign transitions of the detrended error. Zero samples
            // are ignored so a value landing exactly on the mean does not break a run.
            int changes = 0;
            int previousSign = 0;
            for (int i = 0; i < finiteCount; i++)
            {
                double value = signal[i];
                int sign = value > 0.0 ? 1 : (value < 0.0 ? -1 : 0);
                if (sign == 0)
                {
                    continue;
                }

                if (previousSign != 0 && sign != previousSign)
                {
                    changes++;
                }

                previousSign = sign;
            }

            signChanges = changes;

            // Normalize so the spectrum is well scaled for both tiny and huge signals.
            double signalScale = 0.0;
            for (int i = 0; i < finiteCount; i++)
            {
                double abs = Math.Abs(signal[i]);
                if (abs > signalScale)
                {
                    signalScale = abs;
                }
            }

            if (!(signalScale > 0.0) || !IsFinite(signalScale))
            {
                return;
            }

            for (int i = 0; i < finiteCount; i++)
            {
                signal[i] /= signalScale;
            }

            double dt = MedianSampleInterval(time, count);
            if (!(dt > 0.0) || !IsFinite(dt))
            {
                dt = 1.0;
            }

            int sampleCount = finiteCount;
            int maxBin = sampleCount / 2;
            if (maxBin < 1)
            {
                return;
            }

            // Coarse DFT: bins 1..N/2, DC (bin 0) ignored. Precompute twiddle tables.
            double twoPiOverN = 2.0 * Math.PI / sampleCount;
            double[] cosTable = new double[sampleCount];
            double[] sinTable = new double[sampleCount];
            for (int j = 0; j < sampleCount; j++)
            {
                double angle = twoPiOverN * j;
                cosTable[j] = Math.Cos(angle);
                sinTable[j] = Math.Sin(angle);
            }

            int peakBin = 0;
            double peakMagnitude = -1.0;
            for (int k = 1; k <= maxBin; k++)
            {
                double real = 0.0;
                double imaginary = 0.0;
                for (int j = 0; j < sampleCount; j++)
                {
                    int tableIndex = (k * j) % sampleCount;
                    double sample = signal[j];
                    real += sample * cosTable[tableIndex];
                    imaginary -= sample * sinTable[tableIndex];
                }

                double magnitude = Math.Sqrt(real * real + imaginary * imaginary);
                if (magnitude > peakMagnitude)
                {
                    peakMagnitude = magnitude;
                    peakBin = k;
                }
            }

            if (peakBin < 1 || !(peakMagnitude > 0.0) || !IsFinite(peakMagnitude))
            {
                return;
            }

            double period = sampleCount * dt;
            if (!(period > 0.0) || !IsFinite(period))
            {
                return;
            }

            double nyquist = 0.5 / dt;
            double binWidth = 1.0 / period;
            double lowFrequency = (peakBin - 0.5) * binWidth;
            double highFrequency = (peakBin + 0.5) * binWidth;
            if (lowFrequency < 0.0)
            {
                lowFrequency = 0.0;
            }

            if (highFrequency > nyquist)
            {
                highFrequency = nyquist;
            }

            if (highFrequency < lowFrequency)
            {
                highFrequency = lowFrequency;
            }

            // Fine search across the winning coarse bin, then parabolic interpolation.
            int steps = DftRefineSteps;
            double[] fineMagnitudes = new double[steps + 1];
            int bestIndex = 0;
            double bestMagnitude = -1.0;
            for (int s = 0; s <= steps; s++)
            {
                double candidate = lowFrequency + (highFrequency - lowFrequency) * s / steps;
                double magnitude = DftMagnitude(signal, sampleCount, dt, candidate);
                fineMagnitudes[s] = magnitude;
                if (magnitude > bestMagnitude)
                {
                    bestMagnitude = magnitude;
                    bestIndex = s;
                }
            }

            double refinedFrequency = lowFrequency + (highFrequency - lowFrequency) * bestIndex / steps;
            if (bestIndex > 0 && bestIndex < steps)
            {
                double left = fineMagnitudes[bestIndex - 1];
                double center = fineMagnitudes[bestIndex];
                double right = fineMagnitudes[bestIndex + 1];
                double denominator = left - 2.0 * center + right;
                if (IsFinite(denominator) && Math.Abs(denominator) > 1e-18)
                {
                    double delta = 0.5 * (left - right) / denominator;
                    if (delta < -1.0)
                    {
                        delta = -1.0;
                    }

                    if (delta > 1.0)
                    {
                        delta = 1.0;
                    }

                    if (IsFinite(delta))
                    {
                        refinedFrequency = lowFrequency
                            + (highFrequency - lowFrequency) * (bestIndex + delta) / steps;
                    }
                }
            }

            if (refinedFrequency < lowFrequency)
            {
                refinedFrequency = lowFrequency;
            }

            if (refinedFrequency > highFrequency)
            {
                refinedFrequency = highFrequency;
            }

            if (!(refinedFrequency > 0.0) || !IsFinite(refinedFrequency))
            {
                return;
            }

            double refinedMagnitude = DftMagnitude(signal, sampleCount, dt, refinedFrequency);
            if (!(refinedMagnitude > 0.0) || !IsFinite(refinedMagnitude))
            {
                return;
            }

            // Single-sided peak amplitude. The Nyquist bin (even N only) has no conjugate
            // partner, so it uses |X|/N instead of 2|X|/N.
            double normalizedAmplitude;
            if (sampleCount % 2 == 0 && refinedFrequency >= nyquist - nyquist * 1e-6)
            {
                normalizedAmplitude = refinedMagnitude / sampleCount;
            }
            else
            {
                normalizedAmplitude = 2.0 * refinedMagnitude / sampleCount;
            }

            double resultAmplitude = normalizedAmplitude * signalScale;
            if (!IsFinite(resultAmplitude) || resultAmplitude <= DftAmplitudeFloor)
            {
                return;
            }

            frequency = refinedFrequency;
            amplitude = resultAmplitude;
        }

        /// <summary>Magnitude of the DFT of a uniformly sampled signal at an arbitrary frequency.</summary>
        private static double DftMagnitude(double[] signal, int count, double dt, double frequency)
        {
            if (signal == null || count <= 0 || !(dt > 0.0) || !IsFinite(dt) || !IsFinite(frequency))
            {
                return 0.0;
            }

            double omega = 2.0 * Math.PI * frequency * dt;
            double real = 0.0;
            double imaginary = 0.0;
            for (int j = 0; j < count; j++)
            {
                double angle = omega * j;
                double sample = signal[j];
                real += sample * Math.Cos(angle);
                imaginary -= sample * Math.Sin(angle);
            }

            return Math.Sqrt(real * real + imaginary * imaginary);
        }

        private static double SanitizeNonNegative(double value)
        {
            if (!IsFinite(value) || value < 0.0)
            {
                return 0.0;
            }

            return value;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static string FormatMetric(double value)
        {
            if (!IsFinite(value))
            {
                return "0";
            }

            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
