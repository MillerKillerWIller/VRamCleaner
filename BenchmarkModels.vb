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
        Public Property CpuScore As Double
        Public Property MemoryScore As Double
        Public Property GpuTestFps As Double
        Public Property FrameTimeAvgMs As Double
        Public Property FrameTimeP95Ms As Double
        Public Property FrameTimeP99Ms As Double
        Public Property ProcessorCount As Integer
        Public Property SessionBoostActive As Boolean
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
    End Class

    Public Class BenchmarkComparison
        Public Property Baseline As BenchmarkRunResult
        Public Property Boosted As BenchmarkRunResult
        Public Property CpuDeltaPct As Double
        Public Property MemoryDeltaPct As Double
        Public Property FpsDeltaPct As Double
        Public Property P99DeltaPct As Double
        Public Property EstimatedRangeText As String = "Keine Spiel-Kalibrierung – nur A/B-Delta"
    End Class

    ''' <summary>
    ''' Berechnet Vergleich/Delta und formatiert kompakte UI-/Report-Texte.
    ''' Keine Fake-FPS: nur gemessene Werte und explizit markierte lokale Kalibrierung.
    ''' </summary>
    Public NotInheritable Class BenchmarkMath
        Public Const NoCalibrationText As String = "Keine Spiel-Kalibrierung – nur A/B-Delta"

        Public Shared Function BuildComparison(baseline As BenchmarkRunResult, boosted As BenchmarkRunResult, calibration As List(Of CalibrationEntry)) As BenchmarkComparison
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
            Return cmp
        End Function

        Private Shared Function DeltaPct(baselineValue As Double, boostedValue As Double) As Double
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
            Dim line1 = FormatRunLine("Baseline", comparison.Baseline)
            Dim line2 = FormatRunLine("Boosted ", comparison.Boosted)
            Dim line3 = String.Format(inv, "Delta: CPU {0}% | RAM {1}% | FPS {2}% | P99 {3}%",
                FormatSigned(comparison.CpuDeltaPct), FormatSigned(comparison.MemoryDeltaPct),
                FormatSigned(comparison.FpsDeltaPct), FormatSigned(comparison.P99DeltaPct))
            Dim overlayText = "keine"
            If comparison.Boosted.OverlayHints IsNot Nothing AndAlso comparison.Boosted.OverlayHints.Count > 0 Then
                overlayText = String.Join(", ", comparison.Boosted.OverlayHints)
                If overlayText.Length > 34 Then overlayText = overlayText.Substring(0, 31) & "..."
            End If
            Dim calText = comparison.EstimatedRangeText
            If String.Equals(calText, NoCalibrationText, StringComparison.Ordinal) Then calText = "keine (nur A/B-Delta)"
            If calText.Length > 44 Then calText = calText.Substring(0, 41) & "..."
            Dim line4 = "Overlay: " & overlayText & " | Kalib.: " & calText
            Return line1 & Environment.NewLine & line2 & Environment.NewLine & line3 & Environment.NewLine & line4
        End Function

        Private Shared Function FormatRunLine(prefix As String, run As BenchmarkRunResult) As String
            Dim gpuText As String
            If run.GpuTestIncluded AndAlso run.GpuTestFps > 0.0 Then
                gpuText = String.Format(CultureInfo.InvariantCulture, "GPU {0:F1} FPS | P99 {1:F1} ms", run.GpuTestFps, run.FrameTimeP99Ms)
            ElseIf run.GpuTestIncluded Then
                gpuText = "GPU-Test fehlgeschlagen"
            Else
                gpuText = "GPU-Test aus"
            End If
            Return String.Format(CultureInfo.InvariantCulture, "{0}: CPU {1:F1} | RAM {2:F0} MB/s | {3}", prefix, run.CpuScore, run.MemoryScore, gpuText)
        End Function

        Private Shared Function FormatSigned(value As Double) As String
            Return value.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)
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
            sb.AppendLine("Prozessoren: " & bo.ProcessorCount.ToString(inv))
            sb.AppendLine("Overlay-/Recorder-Hinweise: " & If(bo.OverlayHints IsNot Nothing AndAlso bo.OverlayHints.Count > 0, String.Join(", ", bo.OverlayHints), "keine erkannt"))
            sb.AppendLine()
            AppendRunReport(sb, "Baseline (ohne Boost)", b)
            sb.AppendLine()
            AppendRunReport(sb, "Boosted (mit Session-Boost)", bo)
            sb.AppendLine()
            sb.AppendLine("Vergleich (Boosted vs. Baseline):")
            sb.AppendLine("  CPU-Score: " & FormatSigned(comparison.CpuDeltaPct) & " %")
            sb.AppendLine("  Memory-Score: " & FormatSigned(comparison.MemoryDeltaPct) & " %")
            sb.AppendLine("  GPU-Test-FPS: " & FormatSigned(comparison.FpsDeltaPct) & " %")
            sb.AppendLine("  P99-Frametime: " & FormatSigned(comparison.P99DeltaPct) & " % (niedriger = besser)")
            sb.AppendLine("FPS-Bandbreite: " & comparison.EstimatedRangeText)
            sb.AppendLine("Hinweis: Testwerte sind reale Messungen des CPU-/RAM-Blocks bzw. des GPU-Testfensters; kein Fake-FPS. Overlays/Recorder können Messungen verfälschen.")
            If Not String.IsNullOrEmpty(b.ErrorMessage) Then sb.AppendLine("Baseline-Hinweis: " & b.ErrorMessage)
            If Not String.IsNullOrEmpty(bo.ErrorMessage) Then sb.AppendLine("Boosted-Hinweis: " & bo.ErrorMessage)
            If Not String.IsNullOrEmpty(bo.DiagnosticsSnapshot) Then
                sb.AppendLine()
                sb.AppendLine("System-Diagnose (Snapshot):")
                sb.AppendLine(bo.DiagnosticsSnapshot.TrimEnd())
            End If
            Return sb.ToString()
        End Function

        Private Shared Sub AppendRunReport(sb As StringBuilder, title As String, run As BenchmarkRunResult)
            Dim inv = CultureInfo.InvariantCulture
            sb.AppendLine(title & ":")
            sb.AppendLine(String.Format(inv, "  CPU-Score: {0:F2} (Index, Mio. Ops/s)", run.CpuScore))
            sb.AppendLine(String.Format(inv, "  Memory-Score: {0:F1} MB/s", run.MemoryScore))
            If run.GpuTestIncluded AndAlso run.GpuTestFps > 0.0 Then
                sb.AppendLine(String.Format(inv, "  GPU-Testfenster: {0:F2} FPS | Avg {1:F2} ms | P95 {2:F2} ms | P99 {3:F2} ms", run.GpuTestFps, run.FrameTimeAvgMs, run.FrameTimeP95Ms, run.FrameTimeP99Ms))
            ElseIf run.GpuTestIncluded Then
                sb.AppendLine("  GPU-Testfenster: fehlgeschlagen")
            Else
                sb.AppendLine("  GPU-Testfenster: nicht einbezogen")
            End If
            sb.AppendLine("  Session-Boost aktiv: " & If(run.SessionBoostActive, "Ja", "Nein"))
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
                Dim runs As New List(Of String)()
                Dim calibrations As New List(Of String)()
                ReadStoreArrays(runs, calibrations)
                runs.Add(BuildRunJson(run))
                If runs.Count > MaxHistoryEntries Then runs.RemoveRange(0, runs.Count - MaxHistoryEntries)
                Return WriteStore(runs, calibrations)
            Catch
                Return False
            End Try
        End Function

        Public Shared Function AppendCalibration(entry As CalibrationEntry) As Boolean
            If entry Is Nothing OrElse entry.BaselineFps <= 0.0 OrElse entry.BoostedFps <= 0.0 Then Return False
            Try
                Dim runs As New List(Of String)()
                Dim calibrations As New List(Of String)()
                ReadStoreArrays(runs, calibrations)
                calibrations.Add(BuildCalibrationJson(entry))
                If calibrations.Count > MaxHistoryEntries Then calibrations.RemoveRange(0, calibrations.Count - MaxHistoryEntries)
                Return WriteStore(runs, calibrations)
            Catch
                Return False
            End Try
        End Function

        Private Shared Sub ReadStoreArrays(ByRef runs As List(Of String), ByRef calibrations As List(Of String))
            Dim existing = ""
            Dim storePath = GetStorePath()
            If File.Exists(storePath) Then
                Try
                    existing = File.ReadAllText(storePath)
                Catch
                    existing = ""
                End Try
            End If
            runs = ExtractArrayObjects(existing, "Runs")
            calibrations = ExtractArrayObjects(existing, "Calibration")
        End Sub

        Private Shared Function WriteStore(runs As List(Of String), calibrations As List(Of String)) As Boolean
            Try
                Dim storePath = GetStorePath()
                Dim dir = Path.GetDirectoryName(storePath)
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
            Dim inv = CultureInfo.InvariantCulture
            Dim sb As New StringBuilder()
            sb.Append("{")
            sb.Append("""Timestamp"":""").Append(EscapeJson(run.Timestamp)).Append(""",")
            sb.Append("""Label"":""").Append(EscapeJson(run.Label)).Append(""",")
            sb.Append("""CpuScore"":").Append(Num(run.CpuScore)).Append(",")
            sb.Append("""MemoryScore"":").Append(Num(run.MemoryScore)).Append(",")
            sb.Append("""GpuTestFps"":").Append(Num(run.GpuTestFps)).Append(",")
            sb.Append("""FrameTimeAvgMs"":").Append(Num(run.FrameTimeAvgMs)).Append(",")
            sb.Append("""FrameTimeP95Ms"":").Append(Num(run.FrameTimeP95Ms)).Append(",")
            sb.Append("""FrameTimeP99Ms"":").Append(Num(run.FrameTimeP99Ms)).Append(",")
            sb.Append("""ProcessorCount"":").Append(run.ProcessorCount.ToString(inv)).Append(",")
            sb.Append("""SessionBoostActive"":").Append(If(run.SessionBoostActive, "true", "false")).Append(",")
            sb.Append("""GpuTestIncluded"":").Append(If(run.GpuTestIncluded, "true", "false")).Append(",")
            sb.Append("""OverlayHints"":[")
            If run.OverlayHints IsNot Nothing Then
                For i As Integer = 0 To run.OverlayHints.Count - 1
                    If i > 0 Then sb.Append(",")
                    sb.Append("""").Append(EscapeJson(run.OverlayHints(i))).Append("""")
                Next
            End If
            sb.Append("],")
            sb.Append("""DiagnosticsSnapshot"":""").Append(EscapeJson(run.DiagnosticsSnapshot)).Append(""",")
            sb.Append("""ErrorMessage"":""").Append(EscapeJson(run.ErrorMessage)).Append("""")
            sb.Append("}")
            Return sb.ToString()
        End Function

        Public Shared Function BuildCalibrationJson(entry As CalibrationEntry) As String
            If entry Is Nothing Then Return "{}"
            Dim sb As New StringBuilder()
            sb.Append("{")
            sb.Append("""Timestamp"":""").Append(EscapeJson(entry.Timestamp)).Append(""",")
            sb.Append("""Label"":""").Append(EscapeJson(entry.Label)).Append(""",")
            sb.Append("""SourceName"":""").Append(EscapeJson(entry.SourceName)).Append(""",")
            sb.Append("""BaselineFps"":").Append(Num(entry.BaselineFps)).Append(",")
            sb.Append("""BoostedFps"":").Append(Num(entry.BoostedFps))
            sb.Append("}")
            Return sb.ToString()
        End Function

        Public Shared Function LoadCalibration() As List(Of CalibrationEntry)
            Dim list As New List(Of CalibrationEntry)()
            Try
                Dim path = GetStorePath()
                If Not File.Exists(path) Then Return list
                Dim json = File.ReadAllText(path)
                For Each raw In ExtractArrayObjects(json, "Calibration")
                    list.Add(New CalibrationEntry With {
                        .Timestamp = ExtractString(raw, "Timestamp", ""),
                        .Label = ExtractString(raw, "Label", ""),
                        .SourceName = ExtractString(raw, "SourceName", ""),
                        .BaselineFps = ExtractDouble(raw, "BaselineFps", 0.0),
                        .BoostedFps = ExtractDouble(raw, "BoostedFps", 0.0)
                    })
                Next
            Catch
            End Try
            Return list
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
            Dim m = Regex.Match(json, """" & Regex.Escape(key) & """\s*:\s*""((?:[^""\\]|\\.)*)""")
            If m.Success Then Return UnescapeJson(m.Groups(1).Value)
            Return defaultValue
        End Function

        Private Shared Function ExtractDouble(json As String, key As String, defaultValue As Double) As Double
            Dim m = Regex.Match(json, """" & Regex.Escape(key) & """\s*:\s*([-+]?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)")
            If m.Success Then
                Dim parsed As Double
                If Double.TryParse(m.Groups(1).Value, NumberStyles.Float, CultureInfo.InvariantCulture, parsed) Then Return parsed
            End If
            Return defaultValue
        End Function
    End Class

End Namespace
