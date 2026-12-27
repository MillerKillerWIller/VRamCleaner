Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading
Imports System.Threading.Tasks
Imports System.Windows.Forms

Namespace VRAMCleanStarLite

    Friend NotInheritable Class NativeBenchmarkMethods
        <StructLayout(LayoutKind.Sequential)>
        Friend Structure FILETIME
            Public Low As UInteger
            Public High As UInteger
        End Structure

        <DllImport("kernel32.dll", SetLastError:=True)>
        Friend Shared Function GetSystemTimes(ByRef idleTime As FILETIME, ByRef kernelTime As FILETIME, ByRef userTime As FILETIME) As Boolean
        End Function

        <DllImport("user32.dll")>
        Friend Shared Function GetForegroundWindow() As IntPtr
        End Function

        <DllImport("dwmapi.dll")>
        Friend Shared Function DwmIsCompositionEnabled(ByRef enabled As Boolean) As Integer
        End Function

        Friend Shared Function FileTimeToUInt64(ft As FILETIME) As ULong
            Return (CULng(ft.High) << 32) Or CULng(ft.Low)
        End Function
    End Class

    ''' <summary>
    ''' Ehrliche A/B/B/A-Messblöcke: CPU-Mathe-Loop, sequenzieller RAM-Durchsatz plus
    ''' Random-Working-Set größer als L3, optionales GPU-Testfenster im Subprozess.
    ''' Jeder Block: Warmup verwerfen, dann 5–7 kurze Läufe, IQR-Ausreißerfilter,
    ''' getrimmtes Mittel und Streuungsmaße (CV%, P95-P50, NOISY / UNSTABLE).
    ''' Alle Messungen laufen asynchron mit CancellationToken.
    ''' </summary>
    Public NotInheritable Class BenchmarkRunner
        Public Shared Property RestPhaseMs As Integer = 1200
        Public Shared Property PostGpuCooldownMs As Integer = 1500
        Public Shared Property MeasuredRuns As Integer = 5
        Public Shared Property CpuWarmupMs As Integer = 300
        Public Shared Property CpuRunMs As Integer = 450
        Public Shared Property GpuWarmupMs As Integer = 300
        Public Shared Property GpuRunMs As Integer = 900
        Public Shared Property MemoryRandomIterations As Integer = 3000000

        Private Const InterRunPauseMs As Integer = 120
        Private Const MemorySequentialBytes As Long = 64L * 1024 * 1024
        Private Const MemoryWorkingSetBytes As Long = 128L * 1024 * 1024

        Private Class GpuTestSample
            Public Property Fps As Double
            Public Property AvgMs As Double
            Public Property P95Ms As Double
            Public Property P99Ms As Double
            Public Property P999Ms As Double
            Public Property MaxMs As Double
            Public Property P95MinusP50Ms As Double
            Public Property WindowState As String = ""
        End Class

        Private NotInheritable Class SampleStats
            Public Property Central As Double
            Public Property CvPct As Double
            Public Property MedianValue As Double
        End Class

        Public Shared Function BuildAbbaSequence() As String()
            Return {"Baseline", "Boosted", "Boosted", "Baseline"}
        End Function

        Public Shared Async Function MeasureBlockAsync(label As String, includeGpuTest As Boolean, sessionBoostActive As Boolean, diagnosticsSnapshot As String, overlayHints As List(Of String), token As CancellationToken, Optional runIndex As Integer = 0, Optional sessionGroupId As String = "") As Task(Of BenchmarkRunResult)
            Dim runsToMeasure As Integer = Math.Max(5, Math.Min(7, MeasuredRuns))
            Dim result As New BenchmarkRunResult With {
                .Timestamp = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                .Label = label,
                .RunIndex = runIndex,
                .SessionGroupId = If(sessionGroupId, ""),
                .ProcessorCount = Environment.ProcessorCount,
                .SessionBoostActive = sessionBoostActive,
                .GpuTestIncluded = includeGpuTest,
                .DiagnosticsSnapshot = If(diagnosticsSnapshot, ""),
                .OverlayHints = If(overlayHints IsNot Nothing, New List(Of String)(overlayHints), New List(Of String)()),
                .WindowState = GetEnvironmentWindowState()
            }
            Try
                Dim pGuid = ""
                Dim pName = ""
                Dim pErr = ""
                If SystemBooster.TryGetActiveScheme(pGuid, pName, pErr) Then
                    result.PowerPlanGuid = pGuid
                    result.PowerPlanName = pName
                Else
                    result.PowerPlanName = "unbekannt"
                End If
            Catch
                result.PowerPlanName = "unbekannt"
            End Try
            result.TimerResolutionBefore = TimerStatusText()
            result.CpuFrequencyMhz = ReadCpuFrequencyMhz()
            result.CpuUtilizationPct = Await MeasureCpuUtilizationAsync(token).ConfigureAwait(False)
            token.ThrowIfCancellationRequested()

            ' Kurze Ruhephase vor jedem Messblock
            If RestPhaseMs > 0 Then Await Task.Delay(RestPhaseMs, token).ConfigureAwait(False)

            ' ---- CPU-Score: Multi-Core-Mathe-Loop (Warmup verworfen) ----
            Await Task.Run(Of Double)(Function() MeasureCpuOnce(token, CpuWarmupMs), token).ConfigureAwait(False)
            Dim cpuSamples As New List(Of Double)()
            For i As Integer = 1 To runsToMeasure
                token.ThrowIfCancellationRequested()
                Dim sample As Double = Await Task.Run(Of Double)(Function() MeasureCpuOnce(token, CpuRunMs), token).ConfigureAwait(False)
                cpuSamples.Add(sample)
                Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
            Next
            Dim cpuStats = ComputeStats(cpuSamples)
            result.CpuScore = cpuStats.Central
            result.CpuDispersionCvPct = cpuStats.CvPct

            ' ---- Memory-Score: sequenziell + Random-Working-Set > L3 ----
            Dim buffer(((MemoryWorkingSetBytes \ 8) - 1)) As Long
            Await Task.Run(Of Double)(Function() MeasureMemorySequentialOnce(buffer, token), token).ConfigureAwait(False)
            Dim memSamples As New List(Of Double)()
            For i As Integer = 1 To runsToMeasure
                token.ThrowIfCancellationRequested()
                Dim sample As Double = Await Task.Run(Of Double)(Function() MeasureMemorySequentialOnce(buffer, token), token).ConfigureAwait(False)
                memSamples.Add(sample)
                Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
            Next
            Dim memStats = ComputeStats(memSamples)
            result.MemoryScore = memStats.Central
            result.MemoryDispersionCvPct = memStats.CvPct

            Await Task.Run(Of Double)(Function() MeasureMemoryRandomOnce(buffer, Math.Max(100000, MemoryRandomIterations \ 4), token), token).ConfigureAwait(False)
            Dim randSamples As New List(Of Double)()
            For i As Integer = 1 To runsToMeasure
                token.ThrowIfCancellationRequested()
                Dim sample As Double = Await Task.Run(Of Double)(Function() MeasureMemoryRandomOnce(buffer, MemoryRandomIterations, token), token).ConfigureAwait(False)
                randSamples.Add(sample)
                Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
            Next
            Dim randStats = ComputeStats(randSamples)
            result.MemoryRandomScore = randStats.Central
            result.MemoryRandomCvPct = randStats.CvPct

            ' ---- Optionaler GPU/Swapchain-Test im isolierten Subprozess ----
            Dim gpuCv As Double = 0.0
            If includeGpuTest Then
                Try
                    token.ThrowIfCancellationRequested()
                    ' Eigener Warmup-Prozess wird verworfen; im Messprozess läuft zusätzlich
                    ' eine ungemessene JIT-/Zeichen-Warmup-Phase vor der Frame-Erfassung.
                    Await RunGpuTestOnceAsync(GpuWarmupMs, GpuWarmupMs, token).ConfigureAwait(False)
                    Dim fpsSamples As New List(Of Double)()
                    Dim avgSamples As New List(Of Double)()
                    Dim p95Samples As New List(Of Double)()
                    Dim p99Samples As New List(Of Double)()
                    Dim p999Samples As New List(Of Double)()
                    Dim maxSamples As New List(Of Double)()
                    Dim spreadSamples As New List(Of Double)()
                    Dim lastWindowState As String = ""
                    For i As Integer = 1 To runsToMeasure
                        token.ThrowIfCancellationRequested()
                        Await Task.Delay(InterRunPauseMs, token).ConfigureAwait(False)
                        Dim sample = Await RunGpuTestOnceAsync(GpuWarmupMs, GpuRunMs, token).ConfigureAwait(False)
                        fpsSamples.Add(sample.Fps)
                        avgSamples.Add(sample.AvgMs)
                        p95Samples.Add(sample.P95Ms)
                        p99Samples.Add(sample.P99Ms)
                        p999Samples.Add(sample.P999Ms)
                        maxSamples.Add(sample.MaxMs)
                        spreadSamples.Add(sample.P95MinusP50Ms)
                        If Not String.IsNullOrEmpty(sample.WindowState) Then lastWindowState = sample.WindowState
                    Next
                    Dim gpuFpsStats = ComputeStats(fpsSamples)
                    result.GpuTestFps = gpuFpsStats.Central
                    result.FrameTimeAvgMs = ComputeStats(avgSamples).Central
                    result.FrameTimeP95Ms = ComputeStats(p95Samples).Central
                    result.FrameTimeP99Ms = ComputeStats(p99Samples).Central
                    result.FrameTimeP999Ms = ComputeStats(p999Samples).Central
                    result.FrameTimeMaxMs = If(maxSamples.Count > 0, maxSamples.Max(), 0.0)
                    result.FrameTimeP95MinusP50Ms = ComputeStats(spreadSamples).Central
                    gpuCv = gpuFpsStats.CvPct
                    result.GpuDispersionCvPct = gpuCv
                    If Not String.IsNullOrEmpty(lastWindowState) Then result.WindowState = lastWindowState
                    If PostGpuCooldownMs > 0 Then Await Task.Delay(PostGpuCooldownMs, token).ConfigureAwait(False)
                Catch ex As OperationCanceledException
                    Throw
                Catch ex As Exception
                    If token.IsCancellationRequested Then Throw New OperationCanceledException(token)
                    result.ErrorMessage = "GPU-Testfenster fehlgeschlagen: " & ex.Message
                End Try
            End If

            result.TimerResolutionAfter = TimerStatusText()
            Dim noisy As Boolean =
                cpuStats.CvPct > BenchmarkMath.NoiseCvThresholdPct OrElse
                memStats.CvPct > BenchmarkMath.NoiseCvThresholdPct OrElse
                randStats.CvPct > BenchmarkMath.NoiseCvThresholdPct OrElse
                (includeGpuTest AndAlso result.GpuTestFps > 0.0 AndAlso (gpuCv > BenchmarkMath.NoiseCvThresholdPct OrElse result.FrameTimeP95MinusP50Ms > BenchmarkMath.NoiseFrameSpreadThresholdMs))
            result.NoisyFlag = noisy
            result.DispersionStatus = If(noisy, "NOISY / UNSTABLE", "STABIL")
            Return result
        End Function

        Private Shared Function TimerStatusText() As String
            Try
                Return If(TimerResolutionHelper.IsActive, "1 ms aktiv", "aus")
            Catch
                Return "unbekannt"
            End Try
        End Function

        Private Shared Function ReadCpuFrequencyMhz() As Integer
            Try
                Dim value As Object = Microsoft.Win32.Registry.GetValue("HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0)
                If value IsNot Nothing Then Return Convert.ToInt32(value, CultureInfo.InvariantCulture)
            Catch
            End Try
            Return 0
        End Function

        Private Shared Function IsDwmEnabled() As Boolean
            Try
                Dim enabled As Boolean = False
                If NativeBenchmarkMethods.DwmIsCompositionEnabled(enabled) = 0 Then Return enabled
            Catch
            End Try
            Return False
        End Function

        Private Shared Function GetEnvironmentWindowState() As String
            Dim screens As Integer = 1
            Try
                screens = Screen.AllScreens.Length
            Catch
            End Try
            Return String.Format(CultureInfo.InvariantCulture, "Bildschirme={0}; DWM={1}; Testfenster=nicht aktiv", screens, If(IsDwmEnabled(), "an", "aus"))
        End Function

        Private Shared Async Function MeasureCpuUtilizationAsync(token As CancellationToken) As Task(Of Double)
            Try
                Dim idle1, kernel1, user1 As NativeBenchmarkMethods.FILETIME
                Dim idle2, kernel2, user2 As NativeBenchmarkMethods.FILETIME
                If Not NativeBenchmarkMethods.GetSystemTimes(idle1, kernel1, user1) Then Return 0.0
                Await Task.Delay(250, token).ConfigureAwait(False)
                If Not NativeBenchmarkMethods.GetSystemTimes(idle2, kernel2, user2) Then Return 0.0
                Dim idleDelta = NativeBenchmarkMethods.FileTimeToUInt64(idle2) - NativeBenchmarkMethods.FileTimeToUInt64(idle1)
                Dim kernelDelta = NativeBenchmarkMethods.FileTimeToUInt64(kernel2) - NativeBenchmarkMethods.FileTimeToUInt64(kernel1)
                Dim userDelta = NativeBenchmarkMethods.FileTimeToUInt64(user2) - NativeBenchmarkMethods.FileTimeToUInt64(user1)
                Dim total = kernelDelta + userDelta
                If total = 0UL Then Return 0.0
                Dim busy = If(total > idleDelta, total - idleDelta, 0UL)
                Return Math.Max(0.0, Math.Min(100.0, (CDbl(busy) / CDbl(total)) * 100.0))
            Catch ex As OperationCanceledException
                Throw
            Catch
                Return 0.0
            End Try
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

        Private Shared Function MeasureMemorySequentialOnce(buffer As Long(), token As CancellationToken) As Double
            Dim seqLength As Integer = CInt(Math.Min(CLng(buffer.Length), MemorySequentialBytes \ 8L))
            Dim sw As Stopwatch = Stopwatch.StartNew()
            Dim i As Integer = 0
            While i < seqLength
                buffer(i) = i
                If (i And &HFFFFF) = 0 AndAlso token.IsCancellationRequested Then token.ThrowIfCancellationRequested()
                i += 1
            End While
            Dim sum As Long = 0L
            i = 0
            While i < seqLength
                sum += buffer(i)
                If (i And &HFFFFF) = 0 AndAlso token.IsCancellationRequested Then token.ThrowIfCancellationRequested()
                i += 1
            End While
            sw.Stop()
            token.ThrowIfCancellationRequested()
            If sum = Long.MinValue Then buffer(0) = sum
            Dim bytes = CDbl(seqLength) * 8.0 * 2.0
            Dim seconds = Math.Max(0.0001, sw.Elapsed.TotalSeconds)
            Return (bytes / 1048576.0) / seconds
        End Function

        Private Shared Function MeasureMemoryRandomOnce(buffer As Long(), iterations As Integer, token As CancellationToken) As Double
            ' 128-MB-Arbeitsbereich (> L3) mit gestreutem Pseudo-Zufallszugriff.
            Dim mask As Long = CLng(buffer.Length - 1)
            Dim idx As Long = &H12345L
            Dim sum As Long = 0L
            Dim sw As Stopwatch = Stopwatch.StartNew()
            For i As Integer = 1 To iterations
                idx = (idx * 1664525L + 1013904223L) And mask
                Dim p As Integer = CInt(idx)
                sum = sum Xor buffer(p)
                buffer(p) = idx + i
                If (i And &H3FFFF) = 0 AndAlso token.IsCancellationRequested Then token.ThrowIfCancellationRequested()
            Next
            sw.Stop()
            token.ThrowIfCancellationRequested()
            If sum = Long.MinValue Then buffer(0) = sum
            Dim bytes = CDbl(iterations) * 8.0
            Dim seconds = Math.Max(0.0001, sw.Elapsed.TotalSeconds)
            Return (bytes / 1048576.0) / seconds
        End Function

        Private Shared Function ComputeStats(values As List(Of Double)) As SampleStats
            Dim stats As New SampleStats()
            If values Is Nothing OrElse values.Count = 0 Then Return stats
            Dim sorted = values.OrderBy(Function(v) v).ToList()
            stats.MedianValue = MedianOfSorted(sorted)
            Dim avg = sorted.Average()
            If sorted.Count > 1 AndAlso Math.Abs(avg) > 0.000001 Then
                Dim variance = sorted.Sum(Function(v) (v - avg) * (v - avg)) / sorted.Count
                stats.CvPct = (Math.Sqrt(variance) / Math.Abs(avg)) * 100.0
            End If
            ' IQR-Ausreißerfilter
            Dim q1 = MedianOfSorted(sorted.Take(sorted.Count \ 2).ToList())
            Dim upperHalf = sorted.Skip((sorted.Count + 1) \ 2).ToList()
            Dim q3 = MedianOfSorted(upperHalf)
            Dim iqr = q3 - q1
            Dim low = q1 - 1.5 * iqr
            Dim high = q3 + 1.5 * iqr
            Dim filtered = sorted.Where(Function(v) v >= low AndAlso v <= high).ToList()
            If filtered.Count < 3 Then filtered = sorted
            Dim trim As Integer = 0
            If filtered.Count >= 4 Then trim = Math.Max(1, CInt(Math.Floor(filtered.Count * 0.1)))
            Dim startIdx = trim
            Dim endIdx = filtered.Count - 1 - trim
            If endIdx < startIdx Then
                stats.Central = stats.MedianValue
                Return stats
            End If
            Dim sum As Double = 0.0
            For i As Integer = startIdx To endIdx
                sum += filtered(i)
            Next
            stats.Central = sum / (endIdx - startIdx + 1)
            Return stats
        End Function

        Private Shared Function MedianOfSorted(sorted As List(Of Double)) As Double
            If sorted Is Nothing OrElse sorted.Count = 0 Then Return 0.0
            Dim mid = sorted.Count \ 2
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

        Private Shared Async Function RunGpuTestOnceAsync(warmupMs As Integer, durationMs As Integer, token As CancellationToken) As Task(Of GpuTestSample)
            Dim exePath = GetOwnExePath()
            Dim outPath = Path.Combine(Path.GetTempPath(), "VRAMCleanStarLite_gpu_" & Guid.NewGuid().ToString("N") & ".json")
            Dim args = "--gpu-benchmark " & durationMs.ToString(CultureInfo.InvariantCulture) & " """ & outPath & """ " & Math.Max(50, warmupMs).ToString(CultureInfo.InvariantCulture)
            Dim psi As New ProcessStartInfo With {
                .FileName = exePath,
                .Arguments = args,
                .UseShellExecute = False,
                .CreateNoWindow = False,
                .WorkingDirectory = Path.GetDirectoryName(exePath)
            }
            Dim proc As Process = Process.Start(psi)
            If proc Is Nothing Then Throw New InvalidOperationException("GPU-Testprozess konnte nicht gestartet werden.")
            Try
                Dim timeoutMs As Integer = durationMs + warmupMs + 20000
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
                Dim fps, avgMs, p95Ms, p99Ms As Double
                If Not TryReadJsonNumber(json, "Fps", fps) OrElse Not TryReadJsonNumber(json, "AvgMs", avgMs) OrElse Not TryReadJsonNumber(json, "P95Ms", p95Ms) OrElse Not TryReadJsonNumber(json, "P99Ms", p99Ms) Then
                    Throw New InvalidOperationException("GPU-Testergebnis unvollständig.")
                End If
                Dim p999Ms, maxMs, spreadMs As Double
                TryReadJsonNumber(json, "P999Ms", p999Ms)
                TryReadJsonNumber(json, "MaxMs", maxMs)
                TryReadJsonNumber(json, "P95MinusP50Ms", spreadMs)
                Dim focused = TryReadJsonBool(json, "Focused", False)
                Dim minimized = TryReadJsonBool(json, "Minimized", False)
                Dim dwm = TryReadJsonBool(json, "DwmEnabled", IsDwmEnabled())
                Dim monitorsVal As Double = 1.0
                TryReadJsonNumber(json, "MonitorCount", monitorsVal)
                Dim monitorText = CInt(Math.Round(monitorsVal)).ToString(CultureInfo.InvariantCulture)
                Dim windowState = String.Format(CultureInfo.InvariantCulture, "Testfenster: Fokus={0}; minimiert={1}; Monitore={2}; DWM={3}",
                    If(focused, "ja", "nein"), If(minimized, "ja", "nein"), monitorText, If(dwm, "an", "aus"))
                Return New GpuTestSample With {
                    .Fps = fps,
                    .AvgMs = avgMs,
                    .P95Ms = p95Ms,
                    .P99Ms = p99Ms,
                    .P999Ms = p999Ms,
                    .MaxMs = maxMs,
                    .P95MinusP50Ms = spreadMs,
                    .WindowState = windowState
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

        Private Shared Function TryReadJsonBool(json As String, key As String, defaultValue As Boolean) As Boolean
            Dim q As String = Microsoft.VisualBasic.ChrW(34).ToString()
            Dim pattern = q & Regex.Escape(key) & q & "\s*:\s*(true|false)"
            Dim m = Regex.Match(If(json, ""), pattern, RegexOptions.IgnoreCase)
            If Not m.Success Then Return defaultValue
            Return String.Equals(m.Groups(1).Value, "true", StringComparison.OrdinalIgnoreCase)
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
        Public Shared Function RunGpuBenchmarkHost(durationMs As Integer, outputPath As String, Optional warmupMs As Integer = 500) As Integer
            Try
                Using frm As New GpuBenchmarkForm(durationMs, outputPath, warmupMs)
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
    ''' Erst ungemessene JIT-/Zeichen-Warmup-Phase, danach echte Frame-Zeiten inkl.
    ''' P99.9, Max-Frame-Delta und Fokus-/Fensterstatus.
    ''' </summary>
    Friend Class GpuBenchmarkForm
        Inherits Form

        Private Const TestWidth As Integer = 960
        Private Const TestHeight As Integer = 540

        Private ReadOnly _durationMs As Integer
        Private ReadOnly _warmupMs As Integer
        Private ReadOnly _outputPath As String
        Private ReadOnly _bgBrush As LinearGradientBrush
        Private ReadOnly _brushes() As SolidBrush
        Private ReadOnly _textFont As Font
        Private _done As Boolean

        Public Sub New(durationMs As Integer, outputPath As String, Optional warmupMs As Integer = 500)
            _durationMs = Math.Max(300, durationMs)
            _warmupMs = Math.Max(50, warmupMs)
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
                Dim warmupFrames As Integer = 0
                Using screenG As Graphics = Me.CreateGraphics()
                    Dim buf As BufferedGraphics = BufferedGraphicsManager.Current.Allocate(screenG, Me.ClientRectangle)
                    Try
                        Dim g = buf.Graphics
                        g.SmoothingMode = SmoothingMode.AntiAlias
                        ' Strikte Trennung: Warmup (JIT/GDI+/Fenster-Priming) wird nicht gemessen.
                        Dim warmSw As Stopwatch = Stopwatch.StartNew()
                        Dim warmFrame As Integer = 0
                        While warmSw.ElapsedMilliseconds < _warmupMs
                            DrawScene(g, warmFrame)
                            buf.Render(screenG)
                            screenG.Flush(FlushIntention.Sync)
                            warmFrame += 1
                            Application.DoEvents()
                        End While
                        warmupFrames = warmFrame
                        warmSw.Stop()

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
                WriteResult(frameTimes, warmupFrames)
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

        Private Sub WriteResult(frameTimes As List(Of Double), warmupFrames As Integer)
            Dim inv = CultureInfo.InvariantCulture
            Dim focused As Boolean = False
            Try
                focused = (NativeBenchmarkMethods.GetForegroundWindow() = Me.Handle)
            Catch
            End Try
            Dim minimized As Boolean = (Me.WindowState = FormWindowState.Minimized)
            Dim monitorCount As Integer = 1
            Try
                monitorCount = Screen.AllScreens.Length
            Catch
            End Try
            Dim dwm As Boolean = IsDwmEnabledLocal()
            If frameTimes.Count = 0 Then
                File.WriteAllText(_outputPath, String.Format(inv, "{{""Fps"":0,""AvgMs"":0,""P95Ms"":0,""P99Ms"":0,""P999Ms"":0,""MaxMs"":0,""P95MinusP50Ms"":0,""Frames"":0,""WarmupFrames"":{0},""Focused"":{1},""Minimized"":{2},""MonitorCount"":{3},""DwmEnabled"":{4}}}",
                    warmupFrames, If(focused, "true", "false"), If(minimized, "true", "false"), monitorCount, If(dwm, "true", "false")))
                Return
            End If
            Dim total As Double = 0.0
            For Each t In frameTimes
                total += t
            Next
            Dim sorted = frameTimes.OrderBy(Function(x) x).ToList()
            Dim avg = total / frameTimes.Count
            Dim p50 = Percentile(sorted, 0.50)
            Dim p95 = Percentile(sorted, 0.95)
            Dim p99 = Percentile(sorted, 0.99)
            Dim p999 = Percentile(sorted, 0.999)
            Dim maxVal = sorted(sorted.Count - 1)
            Dim fps = If(avg > 0.0, 1000.0 / avg, 0.0)
            Dim sb As New StringBuilder()
            sb.Append("{")
            sb.Append("""Fps"":").Append(fps.ToString("0.######", inv)).Append(",")
            sb.Append("""AvgMs"":").Append(avg.ToString("0.######", inv)).Append(",")
            sb.Append("""P95Ms"":").Append(p95.ToString("0.######", inv)).Append(",")
            sb.Append("""P99Ms"":").Append(p99.ToString("0.######", inv)).Append(",")
            sb.Append("""P999Ms"":").Append(p999.ToString("0.0000", inv)).Append(",")
            sb.Append("""MaxMs"":").Append(maxVal.ToString("0.0000", inv)).Append(",")
            sb.Append("""P95MinusP50Ms"":").Append((p95 - p50).ToString("0.0000", inv)).Append(",")
            sb.Append("""P50Ms"":").Append(p50.ToString("0.0000", inv)).Append(",")
            sb.Append("""Frames"":").Append(frameTimes.Count.ToString(inv)).Append(",")
            sb.Append("""WarmupFrames"":").Append(warmupFrames.ToString(inv)).Append(",")
            sb.Append("""Focused"":").Append(If(focused, "true", "false")).Append(",")
            sb.Append("""Minimized"":").Append(If(minimized, "true", "false")).Append(",")
            sb.Append("""MonitorCount"":").Append(monitorCount.ToString(inv)).Append(",")
            sb.Append("""DwmEnabled"":").Append(If(dwm, "true", "false"))
            sb.Append("}")
            File.WriteAllText(_outputPath, sb.ToString(), New UTF8Encoding(False))
        End Sub

        Private Shared Function IsDwmEnabledLocal() As Boolean
            Try
                Dim enabled As Boolean = False
                If NativeBenchmarkMethods.DwmIsCompositionEnabled(enabled) = 0 Then Return enabled
            Catch
            End Try
            Return False
        End Function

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
