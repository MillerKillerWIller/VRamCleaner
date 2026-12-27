Imports System
Imports System.Globalization
Imports System.Windows.Forms

Friend Module EntryPoint
    <STAThread>
    Sub Main(args As String())
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(False)
        If args IsNot Nothing AndAlso args.Length >= 3 AndAlso String.Equals(args(0), "--gpu-benchmark", StringComparison.OrdinalIgnoreCase) Then
            Dim durationMs As Integer = 2000
            If Not Integer.TryParse(args(1), NumberStyles.Integer, CultureInfo.InvariantCulture, durationMs) Then durationMs = 2000
            Dim warmupMs As Integer = 500
            If args.Length >= 4 Then
                If Not Integer.TryParse(args(3), NumberStyles.Integer, CultureInfo.InvariantCulture, warmupMs) Then warmupMs = 500
            End If
            Environment.Exit(VRAMCleanStarLite.BenchmarkRunner.RunGpuBenchmarkHost(durationMs, args(2), warmupMs))
            Return
        End If
        Application.Run(New VRAMCleanStarLite.MainForm())
    End Sub
End Module
