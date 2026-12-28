Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports System.Text.RegularExpressions

Namespace VRAMCleanStarLite

    Public Class BenchmarkRunResult
        Public Property Timestamp As String = ""
        Public Property Label As String = ""
        Public Property RunIndex As Integer
        Public Property SessionGroupId As String = ""
        Public Property CpuScore As Double
        Public Property MemoryScore As Double
        Public Property MemoryRandomScore As Double
        Public Property GpuTestFps As Double
        Public Property FrameTimeAvgMs As Double
        Public Property FrameTimeP95Ms As Double
        Public Property FrameTimeP99Ms As Double
        Public Property FrameTimeP999Ms As Double
        Public Property FrameTimeMaxMs As Double
        Public Property FrameTimeP95MinusP50Ms As Double
        Public Property CpuDispersionCvPct As Double
        Public Property MemoryDispersionCvPct As Double
        Public Property MemoryRandomCvPct As Double
        Public Property GpuDispersionCvPct As Double
        Public Property NoisyFlag As Boolean
        Public Property DispersionStatus As String = "STABIL"
        Public Property PowerPlanGuid As String = ""
        Public Property PowerPlanName As String = ""
        Public Property TimerResolutionBefore As String = ""
        Public Property TimerResolutionAfter As String = ""
        Public Property CpuFrequencyMhz As Integer
        Public Property CpuUtilizationPct As Double
        Public Property WindowState As String = ""
        Public Property ProcessorCount As Integer
        Public Property SessionBoostActive As Boolean
        Public Property PowerPlanChanged As Boolean
        Public Property GpuTestIncluded As Boolean
        Public Property OverlayHints As New List(Of String)()
        Public Property DiagnosticsSnapshot As String = ""
        Public Property ErrorMessage As String = ""
    End Class

    Public Class CalibrationEntry
        Public Property Timestamp As String = ""
        Public Property Label As String = ""
        Public Property SourceName As String = ""
        Public Property BaselineFps As Double
        Public Property BoostedFps As Double
        Public Property Notes As String = ""
    End Class

    ''' <summary>
    ''' Eine Gruppe zusammengehöriger gespeicherter Läufe (Session/Zeitfenster):
    ''' gepaarter A/B-Vergleich oder Fallback für unvollständige Einzelläufe.
    ''' </summary>
    Public Class BenchmarkHistoryPair
        Public Property Timestamp As String = ""
        Public Property TimeText As String = "?"
        Public Property OrderText As String = ""
        Public Property IsComplete As Boolean
        Public Property BaselineRuns As New List(Of BenchmarkRunResult)()
        Public Property BoostedRuns As New List(Of BenchmarkRunResult)()
        Public Property RunsInOrder As New List(Of BenchmarkRunResult)()
        Public Property Comparison As BenchmarkComparison
        Public Property UnpairedRuns As New List(Of BenchmarkRunResult)()
    End Class

    Public Class BenchmarkComparison
        Public Property Baseline As BenchmarkRunResult
        Public Property Boosted As BenchmarkRunResult
        Public Property CpuDeltaPct As Double
        Public Property MemoryDeltaPct As Double
        Public Property FpsDeltaPct As Double
        Public Property P99DeltaPct As Double
        Public Property EstimatedRangeText As String = "Keine Spiel-Kalibrierung – nur A/B-Delta"
        Public Property PairedOrderText As String = "A/B/B/A"
        Public Property NoiseStatusText As String = "STABIL"
        Public Property IsNoisy As Boolean
    End Class

    ''' <summary>
    ''' Berechnet Vergleich/Delta und formatiert kompakte UI-/Report-Texte.
    ''' Keine Fake-FPS: nur gemessene Werte und explizit markierte lokale Kalibrierung.
    ''' </summary>
    Public NotInheritable Class BenchmarkMath
        Public Const NoCalibrationText As String = "Keine Spiel-Kalibrierung – nur A/B-Delta"
        Public Const NoiseCvThresholdPct As Double = 8.0
        Public Const NoiseFrameSpreadThresholdMs As Double = 4.0
        Public Const ReportHistoryRuns As Integer = 10
        Public Const ReportHistoryPairs As Integer = 5
        Public Const SessionGapMinutes As Double = 10.0

        Public Shared Function BuildComparison(baseline As BenchmarkRunResult, boosted As BenchmarkRunResult, calibration As List(Of CalibrationEntry)) As BenchmarkComparison
            Return BuildComparisonCore(baseline, boosted, calibration)
        End Function

        ''' <summary>
        ''' Paarvergleich für A/B/B/A: mittelt die Blöcke je Zustand und kombiniert
        ''' Intra-Block- und Inter-Block-Streuung (CV) ehrlich als Streuungsmaß.
        ''' </summary>
        Public Shared Function BuildPairedComparison(baselineRuns As IEnumerable(Of BenchmarkRunResult), boostedRuns As IEnumerable(Of BenchmarkRunResult), calibration As List(Of CalibrationEntry)) As BenchmarkComparison
            Dim bList As List(Of BenchmarkRunResult) = If(baselineRuns Is Nothing, New List(Of BenchmarkRunResult)(), baselineRuns.Where(Function(r) r IsNot Nothing).ToList())
            Dim boList As List(Of BenchmarkRunResult) = If(boostedRuns Is Nothing, New List(Of BenchmarkRunResult)(), boostedRuns.Where(Function(r) r IsNot Nothing).ToList())
            If bList.Count = 0 OrElse boList.Count = 0 Then
                Return New BenchmarkComparison With {.PairedOrderText = "A/B/B/A", .EstimatedRangeText = NoCalibrationText}
            End If
            Dim bAgg = AggregateRuns(bList, "Baseline")
            Dim boAgg = AggregateRuns(boList, "Boosted")
            Dim cmp = BuildComparisonCore(bAgg, boAgg, calibration)
            cmp.PairedOrderText = "A/B/B/A"
            cmp.IsNoisy = bAgg.NoisyFlag OrElse boAgg.NoisyFlag
            cmp.NoiseStatusText = If(cmp.IsNoisy, "NOISY / UNSTABLE", "STABIL")
            Return cmp
        End Function

        Private Shared Function BuildComparisonCore(baseline As BenchmarkRunResult, boosted As BenchmarkRunResult, calibration As List(Of CalibrationEntry)) As BenchmarkComparison
            Dim cmp As New BenchmarkComparison With {
                .Baseline = baseline,
                .Boosted = boosted
            }
            If baseline Is Nothing OrElse boosted Is Nothing Then Return cmp
            cmp.CpuDeltaPct = DeltaPct(baseline.CpuScore, boosted.CpuScore)
            cmp.MemoryDeltaPct = DeltaPct(baseline.MemoryScore, boosted.MemoryScore)
            cmp.FpsDeltaPct = DeltaPct(baseline.GpuTestFps, boosted.GpuTestFps)
            cmp.P99DeltaPct = DeltaPct(baseline.FrameTimeP99Ms, boosted.FrameTimeP99Ms)
            cmp.EstimatedRangeText = BuildEstimatedRangeText(baseline, boosted, cmp.FpsDeltaPct, calibration)
            cmp.IsNoisy = baseline.NoisyFlag OrElse boosted.NoisyFlag
            cmp.NoiseStatusText = If(cmp.IsNoisy, "NOISY / UNSTABLE", "STABIL")
            Return cmp
        End Function

        Private Shared Function AggregateRuns(runs As List(Of BenchmarkRunResult), label As String) As BenchmarkRunResult
            Dim last = runs(runs.Count - 1)
            Dim agg As New BenchmarkRunResult With {
                .Timestamp = last.Timestamp,
                .Label = label,
                .RunIndex = 0,
                .ProcessorCount = last.ProcessorCount,
                .GpuTestIncluded = runs.Any(Function(r) r.GpuTestIncluded),
                .SessionBoostActive = runs.Any(Function(r) r.SessionBoostActive),
                .PowerPlanChanged = runs.Any(Function(r) r.PowerPlanChanged),
                .DiagnosticsSnapshot = runs.Select(Function(r) r.DiagnosticsSnapshot).FirstOrDefault(Function(s) Not String.IsNullOrEmpty(s)),
                .PowerPlanGuid = last.PowerPlanGuid,
                .PowerPlanName = last.PowerPlanName,
                .TimerResolutionBefore = runs(0).TimerResolutionBefore,
                .TimerResolutionAfter = last.TimerResolutionAfter,
                .CpuFrequencyMhz = last.CpuFrequencyMhz,
                .CpuUtilizationPct = Mean(runs.Select(Function(r) r.CpuUtilizationPct)),
                .WindowState = runs.Select(Function(r) r.WindowState).LastOrDefault(Function(s) Not String.IsNullOrEmpty(s))
            }
            If last.OverlayHints IsNot Nothing Then agg.OverlayHints = New List(Of String)(last.OverlayHints)
            agg.CpuScore = Mean(runs.Select(Function(r) r.CpuScore))
            agg.MemoryScore = Mean(runs.Select(Function(r) r.MemoryScore))
            agg.MemoryRandomScore = Mean(runs.Select(Function(r) r.MemoryRandomScore))

            Dim gpuRuns = runs.Where(Function(r) r.GpuTestIncluded AndAlso r.GpuTestFps > 0.0).ToList()
            If gpuRuns.Count > 0 Then
                agg.GpuTestFps = Mean(gpuRuns.Select(Function(r) r.GpuTestFps))
                agg.FrameTimeAvgMs = Mean(gpuRuns.Select(Function(r) r.FrameTimeAvgMs))
                agg.FrameTimeP95Ms = Mean(gpuRuns.Select(Function(r) r.FrameTimeP95Ms))
                agg.FrameTimeP99Ms = Mean(gpuRuns.Select(Function(r) r.FrameTimeP99Ms))
                agg.FrameTimeP999Ms = Mean(gpuRuns.Select(Function(r) r.FrameTimeP999Ms))
                agg.FrameTimeMaxMs = gpuRuns.Max(Function(r) r.FrameTimeMaxMs)
                agg.FrameTimeP95MinusP50Ms = Mean(gpuRuns.Select(Function(r) r.FrameTimeP95MinusP50Ms))
            End If

            ' Streuung: Maximum aus Intra-Block-CV und Inter-Block-CV der Blockmittel.
            agg.CpuDispersionCvPct = Math.Max(runs.Max(Function(r) r.CpuDispersionCvPct), CvPct(runs.Select(Function(r) r.CpuScore)))
            agg.MemoryDispersionCvPct = Math.Max(runs.Max(Function(r) r.MemoryDispersionCvPct), CvPct(runs.Select(Function(r) r.MemoryScore)))
            agg.MemoryRandomCvPct = Math.Max(runs.Max(Function(r) r.MemoryRandomCvPct), CvPct(runs.Select(Function(r) r.MemoryRandomScore)))
            If gpuRuns.Count > 0 Then
                agg.GpuDispersionCvPct = Math.Max(gpuRuns.Max(Function(r) r.GpuDispersionCvPct), CvPct(gpuRuns.Select(Function(r) r.GpuTestFps)))
            End If

            Dim errors = runs.Select(Function(r) r.ErrorMessage).Where(Function(s) Not String.IsNullOrWhiteSpace(s)).Distinct().ToList()
            agg.ErrorMessage = String.Join(" | ", errors)

            Dim noisy = runs.Any(Function(r) r.NoisyFlag) OrElse
                        agg.CpuDispersionCvPct > NoiseCvThresholdPct OrElse
                        agg.MemoryDispersionCvPct > NoiseCvThresholdPct OrElse
                        agg.MemoryRandomCvPct > NoiseCvThresholdPct OrElse
                        (agg.GpuTestIncluded AndAlso agg.GpuDispersionCvPct > NoiseCvThresholdPct) OrElse
                        (agg.GpuTestIncluded AndAlso agg.FrameTimeP95MinusP50Ms > NoiseFrameSpreadThresholdMs)
            agg.NoisyFlag = noisy
            agg.DispersionStatus = If(noisy, "NOISY / UNSTABLE", "STABIL")
            Return agg
        End Function

        Private Shared Function Mean(values As IEnumerable(Of Double)) As Double
            If values Is Nothing Then Return 0.0
            Dim count As Integer = 0
            Dim sum As Double = 0.0
            For Each v In values
                If Not Double.IsNaN(v) AndAlso Not Double.IsInfinity(v) Then
                    sum += v
                    count += 1
                End If
            Next
            If count = 0 Then Return 0.0
            Return sum / count
        End Function

        Private Shared Function CvPct(values As IEnumerable(Of Double)) As Double
            If values Is Nothing Then Return 0.0
            Dim list As New List(Of Double)()
            For Each v In values
                If Not Double.IsNaN(v) AndAlso Not Double.IsInfinity(v) Then list.Add(v)
            Next
            If list.Count < 2 Then Return 0.0
            Dim avg = list.Average()
            If Math.Abs(avg) < 0.000001 Then Return 0.0
            Dim variance = list.Sum(Function(v) (v - avg) * (v - avg)) / list.Count
            Return (Math.Sqrt(variance) / Math.Abs(avg)) * 100.0
        End Function

        Public Shared Function DeltaPct(baselineValue As Double, boostedValue As Double) As Double
            If Math.Abs(baselineValue) < 0.000001 Then Return 0.0
            Return ((boostedValue - baselineValue) / baselineValue) * 100.0
        End Function

        Private Shared Function BuildEstimatedRangeText(baseline As BenchmarkRunResult, boosted As BenchmarkRunResult, fpsDeltaPct As Double, calibration As List(Of CalibrationEntry)) As String
            If calibration Is Nothing OrElse calibration.Count = 0 Then Return NoCalibrationText
            Dim entry As CalibrationEntry = Nothing
            For Each candidate In calibration
                If candidate IsNot Nothing AndAlso candidate.BaselineFps > 0.0 AndAlso candidate.BoostedFps > 0.0 Then
                    entry = candidate
                End If
            Next
            If entry Is Nothing Then Return NoCalibrationText
            Dim gameDeltaPct = ((entry.BoostedFps - entry.BaselineFps) / entry.BaselineFps) * 100.0
            Dim sourceName = If(String.IsNullOrWhiteSpace(entry.SourceName), "lokale Referenz", entry.SourceName)
            If baseline IsNot Nothing AndAlso baseline.GpuTestIncluded AndAlso baseline.GpuTestFps > 0.0 AndAlso boosted IsNot Nothing AndAlso boosted.GpuTestIncluded Then
                Dim low = Math.Min(gameDeltaPct, fpsDeltaPct)
                Dim high = Math.Max(gameDeltaPct, fpsDeltaPct)
                Return String.Format(CultureInfo.InvariantCulture, "~ {0:+0.0;-0.0;0.0} bis {1:+0.0;-0.0;0.0} % (lokal kalibriert: {2})", low, high, sourceName)
            End If
            Return String.Format(CultureInfo.InvariantCulture, "~ {0:+0.0;-0.0;0.0} % (lokal kalibriert: {1})", gameDeltaPct, sourceName)
        End Function

        Public Shared Function FormatCompact(comparison As BenchmarkComparison) As String
            If comparison Is Nothing OrElse comparison.Baseline Is Nothing OrElse comparison.Boosted Is Nothing Then
                Return "Benchmark: noch keine Ergebnisse."
            End If
            Dim inv = CultureInfo.InvariantCulture
            Dim b = comparison.Baseline
            Dim bo = comparison.Boosted
            Dim line1 = String.Format(inv, "A/B/B/A Delta: CPU {0}% | RAM {1}% (Random {2}%) | FPS {3}% | P99 {4}%",
                FormatSigned(comparison.CpuDeltaPct), FormatSigned(comparison.MemoryDeltaPct),
                FormatSigned(DeltaPct(b.MemoryRandomScore, bo.MemoryRandomScore)),
                FormatSigned(comparison.FpsDeltaPct), FormatSigned(comparison.P99DeltaPct))
            Dim line2 = FormatRunLine("Basis ", b)
            Dim line3 = FormatRunLine("Boost ", bo)
            Dim line4 = String.Format(inv, "Streuung: CV CPU {0:F1}% / RAM {1:F1}% / GPU {2:F1}% | P95-P50 {3:F1} ms | {4}",
                Math.Max(b.CpuDispersionCvPct, bo.CpuDispersionCvPct),
                Math.Max(b.MemoryDispersionCvPct, bo.MemoryDispersionCvPct),
                Math.Max(b.GpuDispersionCvPct, bo.GpuDispersionCvPct),
                Math.Max(b.FrameTimeP95MinusP50Ms, bo.FrameTimeP95MinusP50Ms),
                If(comparison.IsNoisy, "NOISY / UNSTABLE", "STABIL"))
            Dim basePlan = If(String.IsNullOrWhiteSpace(b.PowerPlanName), "?", b.PowerPlanName)
            Dim boostPlan = If(String.IsNullOrWhiteSpace(bo.PowerPlanName), "?", bo.PowerPlanName)
            Dim boostTag As String
            If bo.PowerPlanChanged Then
                boostTag = "gewechselt, PowerPlanChanged=True"
            ElseIf bo.SessionBoostActive Then
                boostTag = "No-op, PowerPlanChanged=False"
            Else
                boostTag = "Boost inaktiv, PowerPlanChanged=False"
            End If
            Dim line5 = String.Format("Power-Plan: {0} -> {1} ({2}) | Timer {3}->{4} | CPU {5} MHz / {6:F0}%",
                basePlan, boostPlan, boostTag, If(String.IsNullOrWhiteSpace(bo.TimerResolutionBefore), "?", bo.TimerResolutionBefore), If(String.IsNullOrWhiteSpace(bo.TimerResolutionAfter), "?", bo.TimerResolutionAfter),
                bo.CpuFrequencyMhz, bo.CpuUtilizationPct)
            Dim overlayText = "keine"
            If bo.OverlayHints IsNot Nothing AndAlso bo.OverlayHints.Count > 0 Then
                overlayText = String.Join(", ", bo.OverlayHints)
                If overlayText.Length > 34 Then overlayText = overlayText.Substring(0, 31) & "..."
            End If
            Dim calText = comparison.EstimatedRangeText
            If String.Equals(calText, NoCalibrationText, StringComparison.Ordinal) Then calText = "keine (nur A/B-Delta)"
            If calText.Length > 44 Then calText = calText.Substring(0, 41) & "..."
            Dim line6 = "Overlay: " & overlayText & " | Kalib.: " & calText
            Return String.Join(Environment.NewLine, {line1, line2, line3, line4, line5, line6})
        End Function

        Private Shared Function FormatRunLine(prefix As String, run As BenchmarkRunResult) As String
            Dim inv = CultureInfo.InvariantCulture
            Dim gpuText As String
            If run.GpuTestIncluded AndAlso run.GpuTestFps > 0.0 Then
                gpuText = String.Format(inv, "GPU {0:F1} FPS | P99.9 {1:F1} | Max {2:F1} ms", run.GpuTestFps, run.FrameTimeP999Ms, run.FrameTimeMaxMs)
            ElseIf run.GpuTestIncluded Then
                gpuText = "GPU-Test fehlgeschlagen"
            Else
                gpuText = "GPU-Test aus"
            End If
            Return String.Format(inv, "{0}: CPU {1:F0} | RAM {2:F0}/{3:F0} MB/s | {4}", prefix, run.CpuScore, run.MemoryScore, run.MemoryRandomScore, gpuText)
        End Function

        Private Shared Function FormatSigned(value As Double) As String
            Return value.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)
        End Function

        Public Shared Function DescribePowerPlanChange(run As BenchmarkRunResult) As String
            If run Is Nothing Then Return "keine Daten"
            If run.PowerPlanChanged Then Return "PowerPlanChanged=True – Energieprofil gewechselt"
            If run.SessionBoostActive Then Return "PowerPlanChanged=False – Kriterien erfüllt, kein Duplikat/No-op (gleicher Plan)"
            Return "PowerPlanChanged=False – Session-Boost nicht aktiv"
        End Function

        Public Shared Function BuildReportText(comparison As BenchmarkComparison) As String
            If comparison Is Nothing OrElse comparison.Baseline Is Nothing OrElse comparison.Boosted Is Nothing Then
                Return "Kein Benchmark-Ergebnis vorhanden."
            End If
            Dim b = comparison.Baseline
            Dim bo = comparison.Boosted
            Dim inv = CultureInfo.InvariantCulture
            Dim sb As New StringBuilder()
            sb.AppendLine("VRAM-CleanStar Lite – A/B-Session-Benchmark (ehrlich gemessen)")
            sb.AppendLine("Zeit: " & bo.Timestamp)
            sb.AppendLine("Paarung: " & comparison.PairedOrderText & " (2 Blöcke je Zustand: Baseline/Boosted/Boosted/Baseline)")
            sb.AppendLine("Prozessoren: " & bo.ProcessorCount.ToString(inv))
            sb.AppendLine("Overlay-/Recorder-Hinweise: " & If(bo.OverlayHints IsNot Nothing AndAlso bo.OverlayHints.Count > 0, String.Join(", ", bo.OverlayHints), "keine erkannt"))
            sb.AppendLine("Streuungsstatus: " & comparison.NoiseStatusText)
            sb.AppendLine("Streuungsgrund: " & BuildNoiseReasonText(comparison))
            sb.AppendLine("A/B-Boost (PowerPlanChanged): " & DescribePowerPlanChange(bo))
            sb.AppendLine()
            AppendRunReport(sb, "Baseline (Aggregat ohne Boost)", b)
            sb.AppendLine()
            AppendRunReport(sb, "Boosted (Aggregat mit Session-Boost)", bo)
            sb.AppendLine()
            sb.AppendLine("Vergleich (Boosted vs. Baseline, gepaart über A/B/B/A):")
            sb.AppendLine("  CPU-Score: " & FormatSigned(comparison.CpuDeltaPct) & " %")
            sb.AppendLine("  Memory-Score sequenziell: " & FormatSigned(comparison.MemoryDeltaPct) & " %")
            sb.AppendLine("  Memory-Random-Working-Set: " & FormatSigned(DeltaPct(b.MemoryRandomScore, bo.MemoryRandomScore)) & " %")
            sb.AppendLine("  GPU-Test-FPS: " & FormatSigned(comparison.FpsDeltaPct) & " %")
            sb.AppendLine("  P99-Frametime: " & FormatSigned(comparison.P99DeltaPct) & " % (niedriger = besser)")
            AppendCalibrationReport(sb, comparison)
            sb.AppendLine("Hinweis: Testwerte sind reale Messungen der CPU-/RAM-Blöcke bzw. des GPU-Testfensters; kein Fake-FPS. Overlays/Recorder oder hohe Streuung (NOISY / UNSTABLE) können Messungen verfälschen.")
            If Not String.IsNullOrEmpty(b.ErrorMessage) Then sb.AppendLine("Baseline-Hinweis: " & b.ErrorMessage)
            If Not String.IsNullOrEmpty(bo.ErrorMessage) Then sb.AppendLine("Boosted-Hinweis: " & bo.ErrorMessage)
            sb.AppendLine()
            AppendHistoryReport(sb)
            If Not String.IsNullOrEmpty(bo.DiagnosticsSnapshot) Then
                sb.AppendLine()
                sb.AppendLine("System-Diagnose (Snapshot):")
                sb.AppendLine(bo.DiagnosticsSnapshot.TrimEnd())
            End If
            Return sb.ToString()
        End Function

        Public Shared Function BuildNoiseReasonText(comparison As BenchmarkComparison) As String
            If comparison Is Nothing OrElse comparison.Baseline Is Nothing OrElse comparison.Boosted Is Nothing Then Return "keine Daten"
            Dim b = comparison.Baseline
            Dim bo = comparison.Boosted
            Dim inv = CultureInfo.InvariantCulture
            Dim reasons As New List(Of String)()
            Dim cpuCv = Math.Max(b.CpuDispersionCvPct, bo.CpuDispersionCvPct)
            If cpuCv > NoiseCvThresholdPct Then reasons.Add(String.Format(inv, "CPU-CV {0:F1}% > {1:F0}%", cpuCv, NoiseCvThresholdPct))
            Dim ramCv = Math.Max(b.MemoryDispersionCvPct, bo.MemoryDispersionCvPct)
            If ramCv > NoiseCvThresholdPct Then reasons.Add(String.Format(inv, "RAM-CV {0:F1}% > {1:F0}%", ramCv, NoiseCvThresholdPct))
            Dim randCv = Math.Max(b.MemoryRandomCvPct, bo.MemoryRandomCvPct)
            If randCv > NoiseCvThresholdPct Then reasons.Add(String.Format(inv, "RAM-Random-CV {0:F1}% > {1:F0}%", randCv, NoiseCvThresholdPct))
            Dim gpuIncluded = (b.GpuTestIncluded AndAlso b.GpuTestFps > 0.0) OrElse (bo.GpuTestIncluded AndAlso bo.GpuTestFps > 0.0)
            Dim gpuCv = Math.Max(b.GpuDispersionCvPct, bo.GpuDispersionCvPct)
            If gpuIncluded AndAlso gpuCv > NoiseCvThresholdPct Then reasons.Add(String.Format(inv, "GPU-CV {0:F1}% > {1:F0}%", gpuCv, NoiseCvThresholdPct))
            Dim spread = Math.Max(b.FrameTimeP95MinusP50Ms, bo.FrameTimeP95MinusP50Ms)
            If gpuIncluded AndAlso spread > NoiseFrameSpreadThresholdMs Then reasons.Add(String.Format(inv, "GPU P95-P50 {0:F1} ms > {1:F0} ms", spread, NoiseFrameSpreadThresholdMs))
            If reasons.Count = 0 AndAlso comparison.IsNoisy Then reasons.Add("Einzellauf als NOISY markiert (Detail-CV/Frame-Spread im Lauf)")
            If reasons.Count = 0 Then
                Return String.Format(inv, "keine (alle CV <= {0:F0}% und P95-P50 <= {1:F0} ms)", NoiseCvThresholdPct, NoiseFrameSpreadThresholdMs)
            End If
            Return String.Join("; ", reasons)
        End Function

        Private Shared Sub AppendCalibrationReport(sb As StringBuilder, comparison As BenchmarkComparison)
            Dim inv = CultureInfo.InvariantCulture
            sb.AppendLine("FPS-Bandbreite: " & comparison.EstimatedRangeText)
            Dim calibration = BenchmarkStore.LoadCalibration()
            Dim entry As CalibrationEntry = Nothing
            If calibration IsNot Nothing Then
                For Each candidate In calibration
                    If candidate IsNot Nothing AndAlso candidate.BaselineFps > 0.0 AndAlso candidate.BoostedFps > 0.0 Then entry = candidate
                Next
            End If
            If entry Is Nothing Then
                sb.AppendLine("Lokale Kalibrierung: keine – nur A/B-Delta. Referenzpaar (eigene Spiel-FPS ohne/mit Boost) über Button 'Kalibrierung...' oder benchmarks.json eintragbar.")
            Else
                Dim gameDeltaPct = ((entry.BoostedFps - entry.BaselineFps) / entry.BaselineFps) * 100.0
                Dim sourceName = If(String.IsNullOrWhiteSpace(entry.SourceName), "lokale Referenz", entry.SourceName)
                sb.AppendLine(String.Format(inv, "Lokale Kalibrierung (verwendet): Quelle '{0}' | ohne Boost {1:F1} FPS -> mit Boost {2:F1} FPS | Delta {3}% | eingetragen {4}",
                    sourceName, entry.BaselineFps, entry.BoostedFps, FormatSigned(gameDeltaPct), If(String.IsNullOrWhiteSpace(entry.Timestamp), "?", entry.Timestamp)))
                If Not String.IsNullOrWhiteSpace(entry.Notes) Then
                    sb.AppendLine("Kalibrierungs-Notiz: " & entry.Notes.Trim())
                End If
                sb.AppendLine("Kalibrierungs-Einträge in benchmarks.json: " & calibration.Count.ToString(inv))
            End If
        End Sub

        Private Shared Sub AppendHistoryReport(sb As StringBuilder)
            Dim runs = BenchmarkStore.LoadAllRuns()
            If runs.Count = 0 Then
                sb.AppendLine("Historie: noch keine gespeicherten Läufe.")
                Return
            End If
            Dim pairs = GroupRunsIntoPairs(runs)
            If pairs.Count = 0 Then
                sb.AppendLine("Historie: noch keine gespeicherten Läufe.")
                Return
            End If
            Dim take = Math.Min(ReportHistoryPairs, pairs.Count)
            Dim startIdx = pairs.Count - take
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture, "Historie: letzte {0} A/B-Gruppen (von {1} gespeicherten Gruppen, neueste zuletzt; Paarung primär nach SessionGroupId, Fallback Zeitfenster <= {2:F0} min, unvollständige als Einzellauf):",
                take, pairs.Count, SessionGapMinutes))
            For i As Integer = startIdx To pairs.Count - 1
                AppendHistoryPair(sb, pairs(i), startIdx + i + 1)
            Next
        End Sub

        Private Shared Sub AppendHistoryPair(sb As StringBuilder, pair As BenchmarkHistoryPair, groupNumber As Integer)
            If pair Is Nothing Then Return
            If pair.IsComplete AndAlso pair.Comparison IsNot Nothing Then
                sb.AppendLine("  #" & groupNumber.ToString(CultureInfo.InvariantCulture) & " " & BuildHistoryPairLine(pair))
                Return
            End If
            Dim parts As New List(Of String)()
            If pair.BaselineRuns.Count > 0 Then parts.Add(pair.BaselineRuns.Count.ToString(CultureInfo.InvariantCulture) & "x Baseline")
            If pair.BoostedRuns.Count > 0 Then parts.Add(pair.BoostedRuns.Count.ToString(CultureInfo.InvariantCulture) & "x Boosted")
            If pair.UnpairedRuns.Count > 0 Then parts.Add(pair.UnpairedRuns.Count.ToString(CultureInfo.InvariantCulture) & "x sonstige")
            Dim statusText As String
            If pair.BaselineRuns.Count > 0 AndAlso pair.BoostedRuns.Count = 0 Then
                statusText = "unvollständig, nur Baseline"
            ElseIf pair.BoostedRuns.Count > 0 AndAlso pair.BaselineRuns.Count = 0 Then
                statusText = "unvollständig, nur Boosted"
            Else
                statusText = "unvollständig"
            End If
            sb.AppendLine(String.Format(CultureInfo.InvariantCulture, "  #{0} {1} | Einzellauf-Fallback ({2}; {3}):",
                groupNumber, pair.TimeText, statusText, String.Join(", ", parts)))
            For Each run In pair.RunsInOrder
                sb.AppendLine("    " & FormatHistoryLine(run))
            Next
        End Sub

        Public Shared Function GroupRunsIntoPairs(runs As IEnumerable(Of BenchmarkRunResult)) As List(Of BenchmarkHistoryPair)
            Dim result As New List(Of BenchmarkHistoryPair)()
            If runs Is Nothing Then Return result
            Dim current As BenchmarkHistoryPair = Nothing
            Dim currentLastTs As Nullable(Of DateTimeOffset) = Nothing
            Dim currentGroupId As String = ""
            Dim seenKeys As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim lastLabel As String = ""

            For Each run In runs
                If run Is Nothing Then Continue For
                Dim ts = ParseRunTimestamp(run.Timestamp)
                Dim runGroupId = If(run.SessionGroupId, "").Trim()
                Dim startNew As Boolean = False
                If current IsNot Nothing Then
                    If Not String.IsNullOrEmpty(runGroupId) Then
                        ' Primär: explizite Session-/A-B-Gruppen-ID (überschreibt Zeitfenster)
                        If Not String.Equals(currentGroupId, runGroupId, StringComparison.OrdinalIgnoreCase) Then startNew = True
                    ElseIf Not String.IsNullOrEmpty(currentGroupId) Then
                        startNew = True
                    ElseIf ts.HasValue AndAlso currentLastTs.HasValue Then
                        If Math.Abs((ts.Value - currentLastTs.Value).TotalMinutes) > SessionGapMinutes Then startNew = True
                    ElseIf Not ts.HasValue OrElse Not currentLastTs.HasValue Then
                        Dim key = RunGroupKey(run)
                        If run.RunIndex > 0 AndAlso seenKeys.Contains(key) Then
                            startNew = True
                        ElseIf IsBaselineRun(run) AndAlso String.Equals(lastLabel, "A", StringComparison.Ordinal) AndAlso current.BaselineRuns.Count > 0 AndAlso current.BoostedRuns.Count > 0 Then
                            startNew = True
                        End If
                    End If
                End If
                If current Is Nothing OrElse startNew Then
                    If current IsNot Nothing Then result.Add(current)
                    current = New BenchmarkHistoryPair()
                    currentLastTs = Nothing
                    currentGroupId = If(String.IsNullOrEmpty(runGroupId), "", runGroupId)
                    seenKeys.Clear()
                    lastLabel = ""
                ElseIf String.IsNullOrEmpty(currentGroupId) AndAlso Not String.IsNullOrEmpty(runGroupId) Then
                    currentGroupId = runGroupId
                End If
                current.RunsInOrder.Add(run)
                If IsBaselineRun(run) Then
                    current.BaselineRuns.Add(run)
                    lastLabel = "A"
                ElseIf IsBoostedRun(run) Then
                    current.BoostedRuns.Add(run)
                    lastLabel = "B"
                Else
                    current.UnpairedRuns.Add(run)
                    lastLabel = "X"
                End If
                seenKeys.Add(RunGroupKey(run))
                If ts.HasValue Then currentLastTs = ts
                If String.IsNullOrEmpty(current.Timestamp) Then current.Timestamp = run.Timestamp
            Next
            If current IsNot Nothing Then result.Add(current)

            For idx As Integer = 0 To result.Count - 1
                Dim pair = result(idx)
                If String.IsNullOrEmpty(pair.Timestamp) AndAlso pair.RunsInOrder.Count > 0 Then pair.Timestamp = pair.RunsInOrder(0).Timestamp
                pair.TimeText = FormatLocalStamp(pair.Timestamp)
                pair.OrderText = FormatOrderText(pair.RunsInOrder)
                pair.IsComplete = pair.BaselineRuns.Count > 0 AndAlso pair.BoostedRuns.Count > 0
                If pair.IsComplete Then
                    pair.Comparison = BuildPairedComparison(pair.BaselineRuns, pair.BoostedRuns, Nothing)
                    If pair.Comparison IsNot Nothing Then pair.Comparison.PairedOrderText = pair.OrderText
                End If
            Next
            Return result
        End Function

        Public Shared Function BuildHistoryPairLine(pair As BenchmarkHistoryPair) As String
            If pair Is Nothing Then Return ""
            If Not pair.IsComplete OrElse pair.Comparison Is Nothing Then
                Dim parts As New List(Of String)()
                If pair.BaselineRuns.Count > 0 Then parts.Add(pair.BaselineRuns.Count.ToString(CultureInfo.InvariantCulture) & "x Baseline")
                If pair.BoostedRuns.Count > 0 Then parts.Add(pair.BoostedRuns.Count.ToString(CultureInfo.InvariantCulture) & "x Boosted")
                Return String.Format(CultureInfo.InvariantCulture, "{0} | Einzellauf-Fallback (unvollständig: {1})", pair.TimeText, String.Join(", ", parts))
            End If
            Dim inv = CultureInfo.InvariantCulture
            Dim c = pair.Comparison
            Dim b = c.Baseline
            Dim bo = c.Boosted
            Dim order = If(String.IsNullOrWhiteSpace(pair.OrderText), "A/B", pair.OrderText)
            Dim gpuText As String
            If b.GpuTestIncluded AndAlso bo.GpuTestIncluded AndAlso (b.GpuTestFps > 0.0 OrElse bo.GpuTestFps > 0.0) Then
                gpuText = String.Format(inv, " | P99.9 {0:F1}->{1:F1} ms | Max {2:F1}->{3:F1} ms", b.FrameTimeP999Ms, bo.FrameTimeP999Ms, b.FrameTimeMaxMs, bo.FrameTimeMaxMs)
            Else
                gpuText = ""
            End If
            Return String.Format(inv,
                "{0} | {1} ({2}×A, {3}×B) | CPU {4}% | RAM {5}% (Rnd {6}%) | FPS {7}% | P99 {8}%{9} | {10}",
                pair.TimeText, order, pair.BaselineRuns.Count, pair.BoostedRuns.Count,
                FormatSigned(c.CpuDeltaPct), FormatSigned(c.MemoryDeltaPct), FormatSigned(DeltaPct(b.MemoryRandomScore, bo.MemoryRandomScore)),
                FormatSigned(c.FpsDeltaPct), FormatSigned(c.P99DeltaPct), gpuText, c.NoiseStatusText)
        End Function

        Private Shared Function ParseRunTimestamp(text As String) As Nullable(Of DateTimeOffset)
            If String.IsNullOrWhiteSpace(text) Then Return Nothing
            Dim parsed As DateTimeOffset
            If DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, parsed) Then Return parsed
            If DateTimeOffset.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, parsed) Then Return parsed
            Return Nothing
        End Function

        Private Shared Function FormatLocalStamp(text As String) As String
            Dim parsed = ParseRunTimestamp(text)
            If parsed.HasValue Then Return parsed.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            If String.IsNullOrWhiteSpace(text) Then Return "?"
            Return text
        End Function

        Private Shared Function RunGroupKey(run As BenchmarkRunResult) As String
            Return If(run.Label, "").Trim().ToLowerInvariant() & "#" & run.RunIndex.ToString(CultureInfo.InvariantCulture)
        End Function

        Private Shared Function IsBaselineRun(run As BenchmarkRunResult) As Boolean
            Return String.Equals(If(run.Label, "").Trim(), "Baseline", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function IsBoostedRun(run As BenchmarkRunResult) As Boolean
            Return String.Equals(If(run.Label, "").Trim(), "Boosted", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function FormatOrderText(runs As List(Of BenchmarkRunResult)) As String
            Dim labels As New List(Of String)()
            For Each run In runs
                If IsBaselineRun(run) Then
                    labels.Add("A")
                ElseIf IsBoostedRun(run) Then
                    labels.Add("B")
                Else
                    labels.Add("X")
                End If
            Next
            Return String.Join("/", labels)
        End Function

        Private Shared Function FormatHistoryLine(run As BenchmarkRunResult) As String
            Dim inv = CultureInfo.InvariantCulture
            Dim stamp = If(String.IsNullOrWhiteSpace(run.Timestamp), "?", run.Timestamp)
            Dim parsed As DateTimeOffset
            If DateTimeOffset.TryParse(run.Timestamp, CultureInfo.InvariantCulture, DateTimeStyles.None, parsed) Then
                stamp = parsed.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", inv)
            End If
            Dim gpuText As String
            If run.GpuTestIncluded AndAlso run.GpuTestFps > 0.0 Then
                gpuText = String.Format(inv, "GPU {0:F1} FPS | P99.9 {1:F1}/Max {2:F1} ms", run.GpuTestFps, run.FrameTimeP999Ms, run.FrameTimeMaxMs)
            ElseIf run.GpuTestIncluded Then
                gpuText = "GPU fehlgeschlagen"
            Else
                gpuText = "GPU aus"
            End If
            Dim disp = If(String.IsNullOrEmpty(run.DispersionStatus), If(run.NoisyFlag, "NOISY / UNSTABLE", "STABIL"), run.DispersionStatus)
            Return String.Format(inv, "{0} | {1} #{2} | CPU {3:F0} | RAM {4:F0}/{5:F0} MB/s | {6} | CV CPU {7:F1}/RAM {8:F1}/GPU {9:F1}% | {10} | Plan {11}",
                stamp, run.Label, run.RunIndex, run.CpuScore, run.MemoryScore, run.MemoryRandomScore, gpuText,
                run.CpuDispersionCvPct, run.MemoryDispersionCvPct, run.GpuDispersionCvPct, disp, If(String.IsNullOrWhiteSpace(run.PowerPlanName), "?", run.PowerPlanName))
        End Function

        Private Shared Sub AppendRunReport(sb As StringBuilder, title As String, run As BenchmarkRunResult)
            Dim inv = CultureInfo.InvariantCulture
            sb.AppendLine(title & ":")
            sb.AppendLine(String.Format(inv, "  CPU-Score: {0:F1} (Index, Mio. Ops/s) | Streuung CV {1:F2}%", run.CpuScore, run.CpuDispersionCvPct))
            sb.AppendLine(String.Format(inv, "  Memory-Score sequenziell: {0:F1} MB/s (CV {1:F2}%) | Random-Working-Set (>L3): {2:F1} MB/s (CV {3:F2}%)",
                run.MemoryScore, run.MemoryDispersionCvPct, run.MemoryRandomScore, run.MemoryRandomCvPct))
            If run.GpuTestIncluded AndAlso run.GpuTestFps > 0.0 Then
                sb.AppendLine(String.Format(inv, "  GPU-Testfenster: {0:F2} FPS | Avg {1:F2} ms | P95 {2:F2} ms | P99 {3:F2} ms | P99.9 {4:F2} ms | Max {5:F2} ms | P95-P50 {6:F2} ms",
                    run.GpuTestFps, run.FrameTimeAvgMs, run.FrameTimeP95Ms, run.FrameTimeP99Ms, run.FrameTimeP999Ms, run.FrameTimeMaxMs, run.FrameTimeP95MinusP50Ms))
            ElseIf run.GpuTestIncluded Then
                sb.AppendLine("  GPU-Testfenster: fehlgeschlagen")
            Else
                sb.AppendLine("  GPU-Testfenster: nicht einbezogen")
            End If
            sb.AppendLine(String.Format(inv, "  GPU-Streuung CV: {0:F2}% | Fenster/Fokus: {1}", run.GpuDispersionCvPct, If(String.IsNullOrEmpty(run.WindowState), "?", run.WindowState)))
            sb.AppendLine(String.Format(inv, "  Energieprofil: {0} ({1})", If(String.IsNullOrEmpty(run.PowerPlanName), "?", run.PowerPlanName), If(String.IsNullOrEmpty(run.PowerPlanGuid), "?", run.PowerPlanGuid)))
            sb.AppendLine(String.Format(inv, "  Timer-Resolution: vorher {0} -> nachher {1}", If(String.IsNullOrEmpty(run.TimerResolutionBefore), "?", run.TimerResolutionBefore), If(String.IsNullOrEmpty(run.TimerResolutionAfter), "?", run.TimerResolutionAfter)))
            sb.AppendLine(String.Format(inv, "  CPU-Status: {0} MHz | Auslastung {1:F1}% | Kerne {2}", run.CpuFrequencyMhz, run.CpuUtilizationPct, run.ProcessorCount))
            sb.AppendLine("  Streuungsstatus: " & If(String.IsNullOrEmpty(run.DispersionStatus), "STABIL", run.DispersionStatus))
            sb.AppendLine("  Session-Boost aktiv: " & If(run.SessionBoostActive, "Ja", "Nein"))
            sb.AppendLine("  PowerPlanChanged: " & If(run.PowerPlanChanged, "Ja", "Nein") & " (" & DescribePowerPlanChange(run) & ")")
            If Not String.IsNullOrEmpty(run.ErrorMessage) Then sb.AppendLine("  Hinweis: " & run.ErrorMessage)
        End Sub
    End Class

    ''' <summary>
    ''' Persistiert Benchmark-Historie und optionale lokale Kalibrierung unter
    ''' %LocalAppData%\VRAMCleanStarLite\benchmarks.json (atomarer Schreibversuch, Fehler tolerant).
    ''' </summary>
    Public NotInheritable Class BenchmarkStore
        Public Const FileName As String = "benchmarks.json"
        Private Const MaxHistoryEntries As Integer = 200

        Public Shared Function GetStorePath() As String
            Dim dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VRAMCleanStarLite")
            Return Path.Combine(dir, FileName)
        End Function

        Public Shared Function AppendRun(run As BenchmarkRunResult) As Boolean
            If run Is Nothing Then Return False
            Try
                Dim storePath = GetStorePath()
                Dim dir = Path.GetDirectoryName(storePath)
                Dim existing = ""
                If File.Exists(storePath) Then
                    Try
                        existing = File.ReadAllText(storePath)
                    Catch
                        existing = ""
                    End Try
                End If
                Dim runs = ExtractArrayObjects(existing, "Runs")
                Dim calibrations = ExtractArrayObjects(existing, "Calibration")
                runs.Add(BuildRunJson(run))
                If runs.Count > MaxHistoryEntries Then runs.RemoveRange(0, runs.Count - MaxHistoryEntries)

                Dim sb As New StringBuilder()
                sb.AppendLine("{")
                AppendRawArray(sb, "Runs", runs, True)
                AppendRawArray(sb, "Calibration", calibrations, False)
                sb.AppendLine("}")

                Directory.CreateDirectory(dir)
                Dim tmp = storePath & ".tmp"
                File.WriteAllText(tmp, sb.ToString(), New UTF8Encoding(False))
                If File.Exists(storePath) Then
                    Try
                        File.Replace(tmp, storePath, Nothing)
                    Catch
                        File.Copy(tmp, storePath, True)
                        Try
                            File.Delete(tmp)
                        Catch
                        End Try
                    End Try
                Else
                    File.Move(tmp, storePath)
                End If
                Return True
            Catch
                Return False
            End Try
        End Function

        Public Shared Function AppendCalibration(entry As CalibrationEntry) As Boolean
            If entry Is Nothing Then Return False
            Try
                Dim storePath = GetStorePath()
                Dim dir = Path.GetDirectoryName(storePath)
                Dim existing = ""
                If File.Exists(storePath) Then
                    Try
                        existing = File.ReadAllText(storePath)
                    Catch
                        existing = ""
                    End Try
                End If
                Dim runs = ExtractArrayObjects(existing, "Runs")
                Dim calibrations = ExtractArrayObjects(existing, "Calibration")
                calibrations.Add(BuildCalibrationJson(entry))
                If calibrations.Count > 50 Then calibrations.RemoveRange(0, calibrations.Count - 50)

                Dim sb As New StringBuilder()
                sb.AppendLine("{")
                AppendRawArray(sb, "Runs", runs, True)
                AppendRawArray(sb, "Calibration", calibrations, False)
                sb.AppendLine("}")

                Directory.CreateDirectory(dir)
                Dim tmp = storePath & ".tmp"
                File.WriteAllText(tmp, sb.ToString(), New UTF8Encoding(False))
                If File.Exists(storePath) Then
                    Try
                        File.Replace(tmp, storePath, Nothing)
                    Catch
                        File.Copy(tmp, storePath, True)
                        Try
                            File.Delete(tmp)
                        Catch
                        End Try
                    End Try
                Else
                    File.Move(tmp, storePath)
                End If
                Return True
            Catch
                Return False
            End Try
        End Function

        Private Shared Sub AppendRawArray(sb As StringBuilder, name As String, items As List(Of String), trailingComma As Boolean)
            sb.Append("  """).Append(name).Append(""": [").AppendLine()
            For i As Integer = 0 To items.Count - 1
                sb.Append("    ").Append(items(i))
                If i < items.Count - 1 Then sb.Append(","c)
                sb.AppendLine()
            Next
            sb.Append("  ]")
            If trailingComma Then sb.Append(","c)
            sb.AppendLine()
        End Sub

        Public Shared Function BuildRunJson(run As BenchmarkRunResult) As String
            Dim sb As New StringBuilder()
            sb.Append("{")
            AppendStr(sb, "Timestamp", run.Timestamp, True)
            AppendStr(sb, "Label", run.Label, True)
            AppendInt(sb, "RunIndex", run.RunIndex, True)
            AppendStr(sb, "SessionGroupId", run.SessionGroupId, True)
            AppendNum(sb, "CpuScore", run.CpuScore, True)
            AppendNum(sb, "MemoryScore", run.MemoryScore, True)
            AppendNum(sb, "MemoryRandomScore", run.MemoryRandomScore, True)
            AppendNum(sb, "GpuTestFps", run.GpuTestFps, True)
            AppendNum(sb, "FrameTimeAvgMs", run.FrameTimeAvgMs, True)
            AppendNum(sb, "FrameTimeP95Ms", run.FrameTimeP95Ms, True)
            AppendNum(sb, "FrameTimeP99Ms", run.FrameTimeP99Ms, True)
            AppendNum(sb, "FrameTimeP999Ms", run.FrameTimeP999Ms, True)
            AppendNum(sb, "FrameTimeMaxMs", run.FrameTimeMaxMs, True)
            AppendNum(sb, "FrameTimeP95MinusP50Ms", run.FrameTimeP95MinusP50Ms, True)
            AppendNum(sb, "CpuDispersionCvPct", run.CpuDispersionCvPct, True)
            AppendNum(sb, "MemoryDispersionCvPct", run.MemoryDispersionCvPct, True)
            AppendNum(sb, "MemoryRandomCvPct", run.MemoryRandomCvPct, True)
            AppendNum(sb, "GpuDispersionCvPct", run.GpuDispersionCvPct, True)
            AppendBool(sb, "NoisyFlag", run.NoisyFlag, True)
            AppendStr(sb, "DispersionStatus", run.DispersionStatus, True)
            AppendStr(sb, "PowerPlanGuid", run.PowerPlanGuid, True)
            AppendStr(sb, "PowerPlanName", run.PowerPlanName, True)
            AppendStr(sb, "TimerResolutionBefore", run.TimerResolutionBefore, True)
            AppendStr(sb, "TimerResolutionAfter", run.TimerResolutionAfter, True)
            AppendInt(sb, "CpuFrequencyMhz", run.CpuFrequencyMhz, True)
            AppendNum(sb, "CpuUtilizationPct", run.CpuUtilizationPct, True)
            AppendStr(sb, "WindowState", run.WindowState, True)
            AppendInt(sb, "ProcessorCount", run.ProcessorCount, True)
            AppendBool(sb, "SessionBoostActive", run.SessionBoostActive, True)
            AppendBool(sb, "PowerPlanChanged", run.PowerPlanChanged, True)
            AppendBool(sb, "GpuTestIncluded", run.GpuTestIncluded, True)
            sb.Append("""OverlayHints"":[")
            If run.OverlayHints IsNot Nothing Then
                For i As Integer = 0 To run.OverlayHints.Count - 1
                    If i > 0 Then sb.Append(",")
                    sb.Append("""").Append(EscapeJson(run.OverlayHints(i))).Append("""")
                Next
            End If
            sb.Append("],")
            AppendStr(sb, "DiagnosticsSnapshot", run.DiagnosticsSnapshot, True)
            AppendStr(sb, "ErrorMessage", run.ErrorMessage, False)
            sb.Append("}")
            Return sb.ToString()
        End Function

        Private Shared Sub AppendStr(sb As StringBuilder, name As String, value As String, comma As Boolean)
            sb.Append("""").Append(name).Append(""":""").Append(EscapeJson(If(value, ""))).Append("""")
            If comma Then sb.Append(","c)
        End Sub

        Private Shared Sub AppendNum(sb As StringBuilder, name As String, value As Double, comma As Boolean)
            sb.Append("""").Append(name).Append(""":").Append(Num(value))
            If comma Then sb.Append(","c)
        End Sub

        Private Shared Sub AppendInt(sb As StringBuilder, name As String, value As Integer, comma As Boolean)
            sb.Append("""").Append(name).Append(""":").Append(value.ToString(CultureInfo.InvariantCulture))
            If comma Then sb.Append(","c)
        End Sub

        Private Shared Sub AppendBool(sb As StringBuilder, name As String, value As Boolean, comma As Boolean)
            sb.Append("""").Append(name).Append(""":").Append(If(value, "true", "false"))
            If comma Then sb.Append(","c)
        End Sub

        Public Shared Function BuildCalibrationJson(entry As CalibrationEntry) As String
            If entry Is Nothing Then Return "{}"
            Dim sb As New StringBuilder()
            sb.Append("{")
            AppendStr(sb, "Timestamp", entry.Timestamp, True)
            AppendStr(sb, "Label", entry.Label, True)
            AppendStr(sb, "SourceName", entry.SourceName, True)
            AppendNum(sb, "BaselineFps", entry.BaselineFps, True)
            AppendNum(sb, "BoostedFps", entry.BoostedFps, True)
            AppendStr(sb, "Notes", entry.Notes, False)
            sb.Append("}")
            Return sb.ToString()
        End Function

        Public Shared Function LoadCalibration() As List(Of CalibrationEntry)
            Dim list As New List(Of CalibrationEntry)()
            Try
                Dim storePath = GetStorePath()
                If Not File.Exists(storePath) Then Return list
                Dim json = File.ReadAllText(storePath)
                For Each raw In ExtractArrayObjects(json, "Calibration")
                    list.Add(New CalibrationEntry With {
                        .Timestamp = ExtractString(raw, "Timestamp", ""),
                        .Label = ExtractString(raw, "Label", ""),
                        .SourceName = ExtractString(raw, "SourceName", ""),
                        .BaselineFps = ExtractDouble(raw, "BaselineFps", 0.0),
                        .BoostedFps = ExtractDouble(raw, "BoostedFps", 0.0),
                        .Notes = ExtractString(raw, "Notes", "")
                    })
                Next
            Catch
            End Try
            Return list
        End Function

        Public Shared Function LoadAllRuns() As List(Of BenchmarkRunResult)
            Return LoadRecentRuns(MaxHistoryEntries)
        End Function

        Public Shared Function LoadRecentRuns(Optional maxCount As Integer = 10) As List(Of BenchmarkRunResult)
            Dim list As New List(Of BenchmarkRunResult)()
            Try
                Dim storePath = GetStorePath()
                If Not File.Exists(storePath) Then Return list
                Dim raws = ExtractArrayObjects(File.ReadAllText(storePath), "Runs")
                Dim take = Math.Max(1, maxCount)
                Dim startIdx = Math.Max(0, raws.Count - take)
                For i As Integer = startIdx To raws.Count - 1
                    Dim parsed = ParseRun(raws(i))
                    If parsed IsNot Nothing Then list.Add(parsed)
                Next
            Catch
            End Try
            Return list
        End Function

        Private Shared Function ParseRun(raw As String) As BenchmarkRunResult
            If String.IsNullOrWhiteSpace(raw) Then Return Nothing
            Dim run As New BenchmarkRunResult()
            run.Timestamp = ExtractString(raw, "Timestamp", "")
            run.Label = ExtractString(raw, "Label", "")
            run.RunIndex = ExtractInt(raw, "RunIndex", 0)
            run.SessionGroupId = ExtractString(raw, "SessionGroupId", "")
            run.CpuScore = ExtractDouble(raw, "CpuScore", 0.0)
            run.MemoryScore = ExtractDouble(raw, "MemoryScore", 0.0)
            run.MemoryRandomScore = ExtractDouble(raw, "MemoryRandomScore", 0.0)
            run.GpuTestFps = ExtractDouble(raw, "GpuTestFps", 0.0)
            run.FrameTimeAvgMs = ExtractDouble(raw, "FrameTimeAvgMs", 0.0)
            run.FrameTimeP95Ms = ExtractDouble(raw, "FrameTimeP95Ms", 0.0)
            run.FrameTimeP99Ms = ExtractDouble(raw, "FrameTimeP99Ms", 0.0)
            run.FrameTimeP999Ms = ExtractDouble(raw, "FrameTimeP999Ms", 0.0)
            run.FrameTimeMaxMs = ExtractDouble(raw, "FrameTimeMaxMs", 0.0)
            run.FrameTimeP95MinusP50Ms = ExtractDouble(raw, "FrameTimeP95MinusP50Ms", 0.0)
            run.CpuDispersionCvPct = ExtractDouble(raw, "CpuDispersionCvPct", 0.0)
            run.MemoryDispersionCvPct = ExtractDouble(raw, "MemoryDispersionCvPct", 0.0)
            run.MemoryRandomCvPct = ExtractDouble(raw, "MemoryRandomCvPct", 0.0)
            run.GpuDispersionCvPct = ExtractDouble(raw, "GpuDispersionCvPct", 0.0)
            run.NoisyFlag = ExtractBool(raw, "NoisyFlag", False)
            run.DispersionStatus = ExtractString(raw, "DispersionStatus", If(run.NoisyFlag, "NOISY / UNSTABLE", "STABIL"))
            run.PowerPlanGuid = ExtractString(raw, "PowerPlanGuid", "")
            run.PowerPlanName = ExtractString(raw, "PowerPlanName", "")
            run.TimerResolutionBefore = ExtractString(raw, "TimerResolutionBefore", "")
            run.TimerResolutionAfter = ExtractString(raw, "TimerResolutionAfter", "")
            run.CpuFrequencyMhz = ExtractInt(raw, "CpuFrequencyMhz", 0)
            run.CpuUtilizationPct = ExtractDouble(raw, "CpuUtilizationPct", 0.0)
            run.WindowState = ExtractString(raw, "WindowState", "")
            run.ProcessorCount = ExtractInt(raw, "ProcessorCount", 0)
            run.SessionBoostActive = ExtractBool(raw, "SessionBoostActive", False)
            run.PowerPlanChanged = ExtractBool(raw, "PowerPlanChanged", False)
            run.GpuTestIncluded = ExtractBool(raw, "GpuTestIncluded", False)
            run.OverlayHints = ExtractStringArray(raw, "OverlayHints")
            run.DiagnosticsSnapshot = ExtractString(raw, "DiagnosticsSnapshot", "")
            run.ErrorMessage = ExtractString(raw, "ErrorMessage", "")
            Return run
        End Function

        Private Shared Function ExtractInt(json As String, key As String, defaultValue As Integer) As Integer
            Dim parsed = ExtractDouble(json, key, CDbl(defaultValue))
            If Double.IsNaN(parsed) OrElse Double.IsInfinity(parsed) Then Return defaultValue
            Return CInt(Math.Round(parsed))
        End Function

        Private Shared Function ExtractBool(json As String, key As String, defaultValue As Boolean) As Boolean
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim m = Regex.Match(If(json, ""), q & Regex.Escape(key) & q & "\s*:\s*(true|false)", RegexOptions.IgnoreCase)
            If m.Success Then Return String.Equals(m.Groups(1).Value, "true", StringComparison.OrdinalIgnoreCase)
            Return defaultValue
        End Function

        Private Shared Function ExtractStringArray(json As String, key As String) As List(Of String)
            Dim result As New List(Of String)()
            If String.IsNullOrEmpty(json) Then Return result
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim bs As String = Microsoft.VisualBasic.ChrW(92).ToString()
            Dim keyToken = q & key & q
            Dim keyIdx = json.IndexOf(keyToken, StringComparison.Ordinal)
            If keyIdx < 0 Then Return result
            Dim openBracket = json.IndexOf("["c, keyIdx + keyToken.Length)
            If openBracket < 0 Then Return result
            Dim closeBracket = json.IndexOf("]"c, openBracket + 1)
            If closeBracket < 0 Then Return result
            Dim inner = json.Substring(openBracket + 1, closeBracket - openBracket - 1)
            Dim pattern = q & "((?:[^" & q & bs & bs & "]|" & bs & bs & ".)*)" & q
            For Each m As Match In Regex.Matches(inner, pattern)
                result.Add(UnescapeJson(m.Groups(1).Value))
            Next
            Return result
        End Function

        Public Shared Function CountStoredRuns() As Integer
            Try
                Dim storePath = GetStorePath()
                If Not File.Exists(storePath) Then Return 0
                Return ExtractArrayObjects(File.ReadAllText(storePath), "Runs").Count
            Catch
                Return 0
            End Try
        End Function

        Public Shared Function EscapeJson(value As String) As String
            If value Is Nothing Then Return ""
            Dim bs As String = Microsoft.VisualBasic.ChrW(92).ToString()
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim lf As String = Microsoft.VisualBasic.ChrW(10).ToString()
            Dim cr As String = Microsoft.VisualBasic.ChrW(13).ToString()
            Dim tab As String = Microsoft.VisualBasic.ChrW(9).ToString()
            Return value.Replace(bs, bs & bs).Replace(q, bs & q).Replace(lf, bs & "n").Replace(cr, bs & "r").Replace(tab, bs & "t")
        End Function

        Private Shared Function UnescapeJson(value As String) As String
            If value Is Nothing Then Return ""
            Dim bs As String = Microsoft.VisualBasic.ChrW(92).ToString()
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim lf As String = Microsoft.VisualBasic.ChrW(10).ToString()
            Dim cr As String = Microsoft.VisualBasic.ChrW(13).ToString()
            Dim tab As String = Microsoft.VisualBasic.ChrW(9).ToString()
            Return value.Replace(bs & "n", lf).Replace(bs & "r", cr).Replace(bs & "t", tab).Replace(bs & q, q).Replace(bs & bs, bs)
        End Function

        Private Shared Function Num(value As Double) As String
            If Double.IsNaN(value) OrElse Double.IsInfinity(value) Then Return "0"
            Return value.ToString("0.######", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function ExtractArrayObjects(json As String, arrayName As String) As List(Of String)
            Dim result As New List(Of String)()
            If String.IsNullOrEmpty(json) Then Return result
            Dim key = """" & arrayName & """"
            Dim keyIdx = json.IndexOf(key, StringComparison.Ordinal)
            If keyIdx < 0 Then Return result
            Dim openBracket = json.IndexOf("["c, keyIdx + key.Length)
            If openBracket < 0 Then Return result
            Dim i As Integer = openBracket + 1
            Dim inString As Boolean = False
            Dim escaped As Boolean = False
            Dim depth As Integer = 0
            Dim objStart As Integer = -1
            While i < json.Length
                Dim ch = json(i)
                If inString Then
                    If escaped Then
                        escaped = False
                    ElseIf ch = "\"c Then
                        escaped = True
                    ElseIf ch = """"c Then
                        inString = False
                    End If
                Else
                    If ch = """"c Then
                        inString = True
                    ElseIf ch = "{"c Then
                        If depth = 0 Then objStart = i
                        depth += 1
                    ElseIf ch = "}"c Then
                        If depth > 0 Then
                            depth -= 1
                            If depth = 0 AndAlso objStart >= 0 Then
                                result.Add(json.Substring(objStart, i - objStart + 1))
                                objStart = -1
                            End If
                        End If
                    ElseIf ch = "]"c AndAlso depth = 0 Then
                        Exit While
                    End If
                End If
                i += 1
            End While
            Return result
        End Function

        Private Shared Function ExtractString(json As String, key As String, defaultValue As String) As String
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim bs As String = Microsoft.VisualBasic.ChrW(92).ToString()
            Dim pattern = q & Regex.Escape(key) & q & "\s*:\s*" & q & "((?:[^" & q & bs & bs & "]|" & bs & bs & ".)*)" & q
            Dim m = Regex.Match(If(json, ""), pattern)
            If m.Success Then Return UnescapeJson(m.Groups(1).Value)
            Return defaultValue
        End Function

        Private Shared Function ExtractDouble(json As String, key As String, defaultValue As Double) As Double
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim m = Regex.Match(If(json, ""), q & Regex.Escape(key) & q & "\s*:\s*([-+]?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)")
            If m.Success Then
                Dim parsed As Double
                If Double.TryParse(m.Groups(1).Value, NumberStyles.Float, CultureInfo.InvariantCulture, parsed) Then Return parsed
            End If
            Return defaultValue
        End Function
    End Class

End Namespace
