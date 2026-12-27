Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Ehrliche A/B-Messblöcke: CPU-Mathe-Loop, sequenzieller RAM-Durchsatz und optionales
    ''' GPU-Testfenster im Subprozess. Alle Messungen laufen asynchron mit CancellationToken,
    ''' damit die UI nicht einfriert. Median aus 3 Läufen, Warmup wird verworfen.
    ''' </summary>
    Public NotInheritable Class BenchmarkRunner
        Private Const RestPhaseMs As Integer = 1200
        Private Const InterRunPauseMs As Integer = 250
        Private Const CpuWarmupMs As Integer = 300
        Private Const CpuRunMs As Integer = 600
        Private Const MemoryBufferMb As Integer = 64
        Private Const GpuWarmupMs As Integer = 800
        Private Const GpuRunMs As Integer = 2000
        Private Const MeasuredRuns As Integer = 3

        Private Class GpuTestSample
            Public Property Fps As Double
            Public Property AvgMs As Double
            Public Property P95Ms As Double
            Public Property P99Ms As Double
        End Class

        Public Shared Async Function MeasureBlockAsync(label As String, includeGpuTest As Boolean, sessionBoostActive As Boolean, diagnosticsSnapshot As String, overlayHints As List(Of String), token As CancellationToken) As Task(Of BenchmarkRunResult)
            Dim result As New BenchmarkRunResult With {
                .Timestamp = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                .Label = label,
                .ProcessorCount = Environment.ProcessorCount,
                .SessionBoostActive = sessionBoostActive,
                .GpuTestIncluded = includeGpuTest,
                .DiagnosticsSnapshot = If(diagnosticsSnapshot, ""),
                .OverlayHints = If(overlayHints IsNot Nothing, New List(Of String)(overlayHints), New List(Of String)())
            }
            token.ThrowIfCancellationRequested()

            ' Kurze Ruhephase vor jedem Messblock
            Await Task.Delay(RestPhaseMs, token).ConfigureAwait(False)

            ' ---- CPU-Score: Multi-Core-Mathe-Loop ----
            Await Task.Run(Of Double)(Function() MeasureCpuOnce(token, CpuWarmupMs), token).ConfigureAwait(False)
            Dim cpuSamples As New List(Of Double)()
            For i As Integer = 1 To MeasuredRuns
                token.ThrowIfCancellationRequested()
                Dim sample As Double = Await Task.Run(Of Double)(Function() MeasureCpuOnce(token, CpuRunMs), token).ConfigureAwait(False)
                cpuSamples.Add(sample)
                Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
            Next
            result.CpuScore = Median(cpuSamples)

            ' ---- Memory-Score: sequenzieller Lese-/Schreib-Durchsatz ----
            Dim buffer(((MemoryBufferMb * 1024 * 1024) \ 8) - 1) As Long
            Await Task.Run(Of Double)(Function() MeasureMemoryOnce(buffer, token), token).ConfigureAwait(False)
            Dim memSamples As New List(Of Double)()
            For i As Integer = 1 To MeasuredRuns
                token.ThrowIfCancellationRequested()
                Dim sample As Double = Await Task.Run(Of Double)(Function() MeasureMemoryOnce(buffer, token), token).ConfigureAwait(False)
                memSamples.Add(sample)
                Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
            Next
            result.MemoryScore = Median(memSamples)

            ' ---- Optionaler GPU/Swapchain-Test im isolierten Subprozess ----
            If includeGpuTest Then
                Try
                    Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
                    Await RunGpuTestOnceAsync(GpuWarmupMs, token).ConfigureAwait(False)
                    Dim fpsSamples As New List(Of Double)()
                    Dim avgSamples As New List(Of Double)()
                    Dim p95Samples As New List(Of Double)()
                    Dim p99Samples As New List(Of Double)()
                    For i As Integer = 1 To MeasuredRuns
                        token.ThrowIfCancellationRequested()
                        Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
                        Dim sample = Await RunGpuTestOnceAsync(GpuRunMs, token).ConfigureAwait(False)
                        fpsSamples.Add(sample.Fps)
                        avgSamples.Add(sample.AvgMs)
                        p95Samples.Add(sample.P95Ms)
                        p99Samples.Add(sample.P99Ms)
                    Next
                    result.GpuTestFps = Median(fpsSamples)
                    result.FrameTimeAvgMs = Median(avgSamples)
                    result.FrameTimeP95Ms = Median(p95Samples)
                    result.FrameTimeP99Ms = Median(p99Samples)
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    If token.IsCancellationRequested Then Throw New OperationCanceledException(token)
                    result.ErrorMessage = "GPU-Testfenster fehlgeschlagen: " & ex.Message
                End Try
            End If

            Return result
        End Function

        Private Shared Function MeasureCpuOnce(token As CancellationToken, durationMs As Integer) As Double
            Dim workers As Integer = Math.Max(1, Environment.ProcessorCount)
            Dim counts(workers - 1) As Long
            Dim sw As Stopwatch = Stopwatch.StartNew()
            Dim runMs As Long = Math.Max(50, durationMs)
            Dim options As New ParallelOptions With {.CancellationToken = token}
            Parallel.For(0, workers, options, Sub(worker As Integer)
                                                  Dim local As Long = 0L
                                                  Dim x As Double = 1.0000001 + worker * 0.0000001
                                                  While sw.ElapsedMilliseconds < runMs AndAlso Not token.IsCancellationRequested
                                                      Dim i As Integer = 0
                                                      While i < 20000
                                                          x = x * 1.0000001 + 0.0000001
                                                          If x > 1000000.0 Then x = 1.0
                                                          i += 1
                                                      End While
                                                      local += 20000L
                                                  End While
                                                  counts(worker) = local + CLng(Math.Floor(x))
                                              End Sub)
            sw.Stop()
            token.ThrowIfCancellationRequested()
            Dim total As Double = 0.0
            For Each c In counts
                total += c
            Next
            Dim seconds = Math.Max(0.0001, sw.Elapsed.TotalSeconds)
            Return (total / seconds) / 1000000.0
        End Function

        Private Shared Function MeasureMemoryOnce(buffer As Long(), token As CancellationToken) As Double
            Dim sw As Stopwatch = Stopwatch.StartNew()
            Dim i As Integer = 0
            While i < buffer.Length
                buffer(i) = i
                If (i And &HFFFFF) = 0 AndAlso token.IsCancellationRequested Then Exit While
                i += 1
            End While
            token.ThrowIfCancellationRequested()
            Dim sum As Long = 0L
            i = 0
            While i < buffer.Length
                sum += buffer(i)
                If (i And &HFFFFF) = 0 AndAlso token.IsCancellationRequested Then token.ThrowIfCancellationRequested()
                i += 1
            End While
            sw.Stop()
            If sum = Long.MinValue Then buffer(0) = sum
            Dim bytes = CDbl(buffer.Length) * 8.0 * 2.0
            Dim seconds = Math.Max(0.0001, sw.Elapsed.TotalSeconds)
            Return (bytes / 1048576.0) / seconds
        End Function

        Private Shared Function Median(values As List(Of Double)) As Double
            If values Is Nothing OrElse values.Count = 0 Then Return 0.0
            Dim sorted = values.OrderBy(Function(v) v).ToList()
            Dim mid As Integer = sorted.Count \ 2
            If sorted.Count Mod 2 = 1 Then Return sorted(mid)
            Return (sorted(mid - 1) + sorted(mid)) / 2.0
        End Function

        Private Shared Function GetOwnExePath() As String
            Try
                Dim loc = System.Reflection.Assembly.GetExecutingAssembly().Location
                If Not String.IsNullOrEmpty(loc) AndAlso File.Exists(loc) Then Return loc
            Catch
            End Try
            Return Application.ExecutablePath
        End Function

        Private Shared Async Function RunGpuTestOnceAsync(durationMs As Integer, token As CancellationToken) As Task(Of GpuTestSample)
            Dim exePath = GetOwnExePath()
            Dim outPath = Path.Combine(Path.GetTempPath(), "VRAMCleanStarLite_gpu_" & Guid.NewGuid().ToString("N") & ".json")
            Dim psi As New ProcessStartInfo With {
                .FileName = exePath,
                .Arguments = "--gpu-benchmark " & durationMs.ToString(CultureInfo.InvariantCulture) & " """ & outPath & """",
                .UseShellExecute = False,
                .CreateNoWindow = False,
                .WorkingDirectory = Path.GetDirectoryName(exePath)
            }
            Dim proc As Process = Process.Start(psi)
            If proc Is Nothing Then Throw New InvalidOperationException("GPU-Testprozess konnte nicht gestartet werden.")
            Try
                Dim timeoutMs As Integer = durationMs + 15000
                Dim sw As Stopwatch = Stopwatch.StartNew()
                While Not proc.HasExited
                    token.ThrowIfCancellationRequested()
                    If sw.ElapsedMilliseconds > timeoutMs Then
                        Throw New TimeoutException("GPU-Testfenster hat nicht rechtzeitig geantwortet.")
                    End If
                    Await Task.Delay(40, token).ConfigureAwait(False)
                End While
                Dim json = ""
                If File.Exists(outPath) Then
                    Try
                        json = File.ReadAllText(outPath)
                    Catch
                    End Try
                End If
                If proc.ExitCode <> 0 Then
                    Dim errText = ExtractJsonString(json, "Error")
                    Throw New InvalidOperationException("GPU-Testprozess endete mit ExitCode " & proc.ExitCode.ToString(CultureInfo.InvariantCulture) & If(String.IsNullOrEmpty(errText), "", ": " & errText))
                End If
                If String.IsNullOrEmpty(json) Then Throw New InvalidOperationException("GPU-Testergebnis fehlt.")
                If json.IndexOf("""Error""", StringComparison.Ordinal) >= 0 Then
                    Dim errMsg = ExtractJsonString(json, "Error")
                    Throw New InvalidOperationException(If(String.IsNullOrEmpty(errMsg), "GPU-Testfenster meldete einen Fehler.", errMsg))
                End If
                Dim fps, avg, p95, p99 As Double
                If Not TryReadJsonNumber(json, "Fps", fps) OrElse Not TryReadJsonNumber(json, "AvgMs", avg) OrElse Not TryReadJsonNumber(json, "P95Ms", p95) OrElse Not TryReadJsonNumber(json, "P99Ms", p99) Then
                    Throw New InvalidOperationException("GPU-Testergebnis unvollständig.")
                End If
                Return New GpuTestSample With {
                    .Fps = fps,
                    .AvgMs = avg,
                    .P95Ms = p95,
                    .P99Ms = p99
                }
            Finally
                Try
                    If Not proc.HasExited Then proc.Kill()
                Catch
                End Try
                proc.Dispose()
                Try
                    If File.Exists(outPath) Then File.Delete(outPath)
                Catch
                End Try
            End Try
        End Function

        Private Shared Function TryReadJsonNumber(json As String, key As String, ByRef value As Double) As Boolean
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim pattern = q & Regex.Escape(key) & q & "\s*:\s*([-+]?[0-9]*\.?[0-9]+(?:[eE][-+]?[0-9]+)?)"
            Dim m = Regex.Match(If(json, ""), pattern)
            If Not m.Success Then Return False
            Return Double.TryParse(m.Groups(1).Value, NumberStyles.Float, CultureInfo.InvariantCulture, value)
        End Function

        Private Shared Function ExtractJsonString(json As String, key As String) As String
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim bs As String = Microsoft.VisualBasic.ChrW(92).ToString()
            Dim pattern = q & Regex.Escape(key) & q & "\s*:\s*" & q & "((?:[^" & q & bs & bs & "]|" & bs & bs & ".)*)" & q
            Dim m = Regex.Match(If(json, ""), pattern)
            If m.Success Then Return m.Groups(1).Value
            Return ""
        End Function

        ''' <summary>
        ''' Einstieg des Subprozesses: zeigt das isolierte Testfenster, misst Frames und schreibt
        ''' das Ergebnis als JSON. Gibt 0 bei Erfolg zurück.
        ''' </summary>
        Public Shared Function RunGpuBenchmarkHost(durationMs As Integer, outputPath As String) As Integer
            Try
                Using frm As New GpuBenchmarkForm(durationMs, outputPath)
                    Application.Run(frm)
                End Using
                Return If(File.Exists(outputPath), 0, 2)
            Catch ex As Exception
                Try
                    File.WriteAllText(outputPath, "{""Error"":""" & BenchmarkStore.EscapeJson(ex.Message) & """}")
                Catch
                End Try
                Return 1
            End Try
        End Function

    End Class

    ''' <summary>
    ''' Isoliertes Testfenster (feste Basisauflösung 960x540, GDI+ ohne VSync).
    ''' Misst echte Frame-Zeiten des Testfensters; keine Hochrechnung auf Spiele.
    ''' </summary>
    Friend Class GpuBenchmarkForm
        Inherits Form

        Private Const TestWidth As Integer = 960
        Private Const TestHeight As Integer = 540

        Private ReadOnly _durationMs As Integer
        Private ReadOnly _outputPath As String
        Private ReadOnly _bgBrush As LinearGradientBrush
        Private ReadOnly _brushes() As SolidBrush
        Private ReadOnly _textFont As Font
        Private _done As Boolean

        Public Sub New(durationMs As Integer, outputPath As String)
            _durationMs = Math.Max(500, durationMs)
            _outputPath = outputPath
            Me.Text = "VRAM-CleanStar GPU-Testfenster"
            Me.ClientSize = New Size(TestWidth, TestHeight)
            Me.FormBorderStyle = FormBorderStyle.FixedSingle
            Me.MaximizeBox = False
            Me.MinimizeBox = False
            Me.ControlBox = False
            Me.StartPosition = FormStartPosition.CenterScreen
            Me.ShowInTaskbar = True
            Me.DoubleBuffered = True
            Me.BackColor = Color.Black
            Dim colors As Color() = {
                Color.FromArgb(59, 130, 246), Color.FromArgb(16, 185, 129), Color.FromArgb(245, 158, 11),
                Color.FromArgb(239, 68, 68), Color.FromArgb(139, 92, 246), Color.FromArgb(236, 72, 153),
                Color.FromArgb(6, 182, 212), Color.FromArgb(250, 204, 21), Color.FromArgb(34, 197, 94),
                Color.FromArgb(99, 102, 241), Color.FromArgb(249, 115, 22), Color.FromArgb(20, 184, 166)
            }
            _brushes = colors.Select(Function(c) New SolidBrush(c)).ToArray()
            _bgBrush = New LinearGradientBrush(New Rectangle(0, 0, TestWidth, TestHeight), Color.FromArgb(10, 14, 30), Color.FromArgb(60, 20, 70), 45.0F)
            _textFont = New Font("Segoe UI", 12.0F, FontStyle.Bold, GraphicsUnit.Point)
            AddHandler Me.Shown, AddressOf OnShownMeasure
        End Sub

        Private Sub OnShownMeasure(sender As Object, e As EventArgs)
            If _done Then Return
            _done = True
            Try
                Dim frameTimes As New List(Of Double)()
                Using screenG As Graphics = Me.CreateGraphics()
                    Dim buf As BufferedGraphics = BufferedGraphicsManager.Current.Allocate(screenG, Me.ClientRectangle)
                    Try
                        Dim g = buf.Graphics
                        g.SmoothingMode = SmoothingMode.AntiAlias
                        Dim sw As Stopwatch = Stopwatch.StartNew()
                        Dim lastMs As Double = 0.0
                        Dim frame As Integer = 0
                        While sw.ElapsedMilliseconds < _durationMs
                            DrawScene(g, frame)
                            buf.Render(screenG)
                            screenG.Flush(FlushIntention.Sync)
                            Dim nowMs As Double = sw.Elapsed.TotalMilliseconds
                            Dim dt As Double = nowMs - lastMs
                            If dt > 0.0 Then frameTimes.Add(dt)
                            lastMs = nowMs
                            frame += 1
                            Application.DoEvents()
                        End While
                        sw.Stop()
                    Finally
                        buf.Dispose()
                    End Try
                End Using
                WriteResult(frameTimes)
            Catch ex As Exception
                Try
                    File.WriteAllText(_outputPath, "{""Error"":""" & BenchmarkStore.EscapeJson(ex.Message) & """}")
                Catch
                End Try
            End Try
            Me.Close()
        End Sub

        Private Sub DrawScene(g As Graphics, frame As Integer)
            Dim w = Me.ClientSize.Width
            Dim h = Me.ClientSize.Height
            g.FillRectangle(_bgBrush, 0, 0, w, h)
            Dim phase As Double = frame * 0.02
            For i As Integer = 0 To 159
                Dim a As Double = phase + i * 0.392699081698724
                Dim radius As Double = 40.0 + (i Mod 7) * 28.0
                Dim cx As Double = w * 0.5 + Math.Cos(a * (1.0 + (i Mod 3) * 0.1)) * radius * 4.0
                Dim cy As Double = h * 0.5 + Math.Sin(a * 0.7) * radius * 2.4
                Dim size As Single = CSng(18 + (i Mod 5) * 12)
                g.FillEllipse(_brushes(i Mod _brushes.Length), CSng(cx - size / 2.0F), CSng(cy - size / 2.0F), size, size)
            Next
            g.DrawString("VRAM-CleanStar GPU-Testfenster  Frame " & frame.ToString(CultureInfo.InvariantCulture), _textFont, Brushes.White, 14.0F, 12.0F)
        End Sub

        Private Sub WriteResult(frameTimes As List(Of Double))
            Dim inv = CultureInfo.InvariantCulture
            If frameTimes.Count = 0 Then
                File.WriteAllText(_outputPath, "{""Fps"":0,""AvgMs"":0,""P95Ms"":0,""P99Ms"":0,""Frames"":0}")
                Return
            End If
            Dim total As Double = 0.0
            For Each t In frameTimes
                total += t
            Next
            Dim sorted = frameTimes.OrderBy(Function(x) x).ToList()
            Dim avg = total / frameTimes.Count
            Dim p95 = Percentile(sorted, 0.95)
            Dim p99 = Percentile(sorted, 0.99)
            Dim fps = If(avg > 0.0, 1000.0 / avg, 0.0)
            Dim sb As New StringBuilder()
            sb.Append("{")
            sb.Append("""Fps"":").Append(fps.ToString("0.######", inv)).Append(",")
            sb.Append("""AvgMs"":").Append(avg.ToString("0.######", inv)).Append(",")
            sb.Append("""P95Ms"":").Append(p95.ToString("0.######", inv)).Append(",")
            sb.Append("""P99Ms"":").Append(p99.ToString("0.######", inv)).Append(",")
            sb.Append("""Frames"":").Append(frameTimes.Count.ToString(inv))
            sb.Append("}")
            File.WriteAllText(_outputPath, sb.ToString(), New UTF8Encoding(False))
        End Sub

        Private Shared Function Percentile(sortedValues As List(Of Double), p As Double) As Double
            If sortedValues.Count = 0 Then Return 0.0
            Dim idx As Integer = CInt(Math.Ceiling(p * sortedValues.Count)) - 1
            If idx < 0 Then idx = 0
            If idx >= sortedValues.Count Then idx = sortedValues.Count - 1
            Return sortedValues(idx)
        End Function

        Protected Overrides Sub Dispose(disposing As Boolean)
            If disposing Then
                Try
                    _bgBrush.Dispose()
                Catch
                End Try
                If _brushes IsNot Nothing Then
                    For Each b In _brushes
                        Try
                            b.Dispose()
                        Catch
                        End Try
                    Next
                End If
                Try
                    _textFont.Dispose()
                Catch
                End Try
            End If
            MyBase.Dispose(disposing)
        End Sub
    End Class

End Namespace
