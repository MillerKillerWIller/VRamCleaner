Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.IO
Imports System.Text
Imports System.Text.RegularExpressions
Imports Microsoft.VisualBasic

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Persistente Benutzereinstellungen in %LocalAppData%\VRAMCleanStarLite\settings.json.
    ''' Nur lokale Konfiguration, keine Registry-Schreibzugriffe.
    ''' </summary>
    Public Class SettingsStore
        Private Const SettingsFileName As String = "settings.json"
        Private Const AppFolderName As String = "VRAMCleanStarLite"

        Public Property MinVramMB As Double = 20.0
        Public Property MinRamMB As Double = 100.0
        Public Property MinCpuPercent As Double = 3.0
        Public Property LastScanMode As ScanMode = ScanMode.CpuBooster
        Public Property AutoGameDetectEnabled As Boolean = True
        Public Property AutoSessionEnabled As Boolean = False
        Public Property QuickBoostHotkeyEnabled As Boolean = False
        Public Property GameAboveNormalEnabled As Boolean = False
        Public Property SessionTimer1msEnabled As Boolean = False
        Public Property BackgroundAffinityEnabled As Boolean = False
        Public Property UserWhitelist As New List(Of String)()
        Public Property UserBlacklist As New List(Of String)()
        Public Property UserGameExes As New List(Of String)()

        Public Shared Function NormalizeProcessName(raw As String) As String
            If String.IsNullOrWhiteSpace(raw) Then Return Nothing
            Try
                Dim n = raw.Trim().Trim(""""c).Trim()
                If n.Length = 0 Then Return Nothing
                If n.Contains("\") OrElse n.Contains("/") Then n = Path.GetFileName(n)
                While n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    n = n.Substring(0, n.Length - 4)
                End While
                n = n.Trim().ToLowerInvariant()
                If n.Length < 1 OrElse n.Length > 200 Then Return Nothing
                Dim invalidChars() As Char = {""""c, "/"c, ":"c, "*"c, "?"c, "\"c, "<"c, ">"c, "|"c}
                If n.IndexOfAny(invalidChars) >= 0 Then Return Nothing
                If Regex.IsMatch(n, "^\.+$") Then Return Nothing
                Return n
            Catch
                Return Nothing
            End Try
        End Function

        Public Shared Function AddNormalized(target As List(Of String), raw As String) As Boolean
            If target Is Nothing Then Return False
            Dim key = NormalizeProcessName(raw)
            If String.IsNullOrEmpty(key) Then Return False
            If target.Exists(Function(x) String.Equals(NormalizeProcessName(x), key, StringComparison.OrdinalIgnoreCase)) Then Return False
            target.Add(key)
            Return True
        End Function

        Public Shared Function RemoveNormalized(target As List(Of String), raw As String) As Boolean
            If target Is Nothing Then Return False
            Dim key = NormalizeProcessName(raw)
            If String.IsNullOrEmpty(key) Then Return False
            Dim removed As Boolean = False
            For i As Integer = target.Count - 1 To 0 Step -1
                If String.Equals(NormalizeProcessName(target(i)), key, StringComparison.OrdinalIgnoreCase) Then
                    target.RemoveAt(i)
                    removed = True
                End If
            Next
            Return removed
        End Function

        Public Function IsWhitelisted(nameKey As String) As Boolean
            Return ContainsNormalized(UserWhitelist, nameKey)
        End Function

        Public Function IsBlacklisted(nameKey As String) As Boolean
            Return ContainsNormalized(UserBlacklist, nameKey)
        End Function

        Public Function IsUserGame(nameKey As String) As Boolean
            Return ContainsNormalized(UserGameExes, nameKey)
        End Function

        Private Shared Function ContainsNormalized(list As List(Of String), nameKey As String) As Boolean
            If list Is Nothing Then Return False
            Dim key = NormalizeProcessName(nameKey)
            If String.IsNullOrEmpty(key) Then Return False
            For Each item In list
                If String.Equals(NormalizeProcessName(item), key, StringComparison.OrdinalIgnoreCase) Then Return True
            Next
            Return False
        End Function

        Private Sub NormalizeLists()
            UserWhitelist = NormalizeList(UserWhitelist)
            UserBlacklist = NormalizeList(UserBlacklist)
            UserGameExes = NormalizeList(UserGameExes)
            If Double.IsNaN(MinVramMB) OrElse Double.IsInfinity(MinVramMB) Then MinVramMB = 20.0
            If Double.IsNaN(MinRamMB) OrElse Double.IsInfinity(MinRamMB) Then MinRamMB = 100.0
            If Double.IsNaN(MinCpuPercent) OrElse Double.IsInfinity(MinCpuPercent) Then MinCpuPercent = 3.0
            MinVramMB = Math.Max(1.0, Math.Min(10000.0, MinVramMB))
            MinRamMB = Math.Max(1.0, Math.Min(10000.0, MinRamMB))
            MinCpuPercent = Math.Max(0.0, Math.Min(100.0, MinCpuPercent))
            If LastScanMode <> ScanMode.VramOnly AndAlso LastScanMode <> ScanMode.BackgroundOnly AndAlso LastScanMode <> ScanMode.CpuBooster AndAlso LastScanMode <> ScanMode.GameBooster Then
                LastScanMode = ScanMode.CpuBooster
            End If
        End Sub

        Private Shared Function NormalizeList(source As IEnumerable(Of String)) As List(Of String)
            Dim result As New List(Of String)()
            If source Is Nothing Then Return result
            For Each raw In source
                Dim key = NormalizeProcessName(raw)
                If String.IsNullOrEmpty(key) Then Continue For
                Dim exists = False
                For Each existing In result
                    If String.Equals(existing, key, StringComparison.OrdinalIgnoreCase) Then
                        exists = True
                        Exit For
                    End If
                Next
                If Not exists Then result.Add(key)
            Next
            Return result
        End Function

        Private Shared Function GetSettingsDirectories() As List(Of String)
            Dim dirs As New List(Of String)()
            Try
                Dim localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                If Not String.IsNullOrWhiteSpace(localAppData) Then dirs.Add(Path.Combine(localAppData, AppFolderName))
            Catch
            End Try
            Try
                Dim baseDir = AppDomain.CurrentDomain.BaseDirectory
                If Not String.IsNullOrWhiteSpace(baseDir) Then dirs.Add(baseDir)
            Catch
            End Try
            Return dirs
        End Function

        Public Shared Function Load() As SettingsStore
            Dim settings As New SettingsStore()
            For Each folder As String In GetSettingsDirectories()
                Dim settingsPath = Path.Combine(folder, SettingsFileName)
                Try
                    If File.Exists(settingsPath) Then
                        Dim json = File.ReadAllText(settingsPath)
                        settings.ApplyJson(json)
                        Exit For
                    End If
                Catch
                End Try
            Next
            settings.NormalizeLists()
            Return settings
        End Function

        Public Function Save() As Boolean
            NormalizeLists()
            Dim json = BuildJson()
            For Each folder As String In GetSettingsDirectories()
                Try
                    Directory.CreateDirectory(folder)
                    Dim target = Path.Combine(folder, SettingsFileName)
                    Dim tmp = target & ".tmp"
                    File.WriteAllText(tmp, json, New UTF8Encoding(False))
                    If File.Exists(target) Then File.Delete(target)
                    File.Move(tmp, target)
                    Return True
                Catch
                    Try
                        Dim target = Path.Combine(folder, SettingsFileName)
                        If File.Exists(target & ".tmp") Then File.Delete(target & ".tmp")
                    Catch
                    End Try
                End Try
            Next
            Return False
        End Function

        Private Sub ApplyJson(json As String)
            If String.IsNullOrWhiteSpace(json) Then Return
            MinVramMB = ExtractDouble(json, "MinVramMB", MinVramMB)
            MinRamMB = ExtractDouble(json, "MinRamMB", MinRamMB)
            MinCpuPercent = ExtractDouble(json, "MinCpuPercent", MinCpuPercent)
            Dim modeValue = ExtractInt(json, "LastScanMode", CInt(LastScanMode))
            Select Case modeValue
                Case 0 : LastScanMode = ScanMode.VramOnly
                Case 1 : LastScanMode = ScanMode.CpuBooster
                Case 2 : LastScanMode = ScanMode.BackgroundOnly
                Case 3 : LastScanMode = ScanMode.CpuBooster
                Case Else : LastScanMode = ScanMode.CpuBooster
            End Select
            AutoGameDetectEnabled = ExtractBool(json, "AutoGameDetectEnabled", AutoGameDetectEnabled)
            AutoSessionEnabled = ExtractBool(json, "AutoSessionEnabled", AutoSessionEnabled)
            QuickBoostHotkeyEnabled = ExtractBool(json, "QuickBoostHotkeyEnabled", QuickBoostHotkeyEnabled)
            GameAboveNormalEnabled = ExtractBool(json, "GameAboveNormalEnabled", GameAboveNormalEnabled)
            SessionTimer1msEnabled = ExtractBool(json, "SessionTimer1msEnabled", SessionTimer1msEnabled)
            BackgroundAffinityEnabled = ExtractBool(json, "BackgroundAffinityEnabled", BackgroundAffinityEnabled)
            UserWhitelist = ExtractStringArray(json, "UserWhitelist")
            UserBlacklist = ExtractStringArray(json, "UserBlacklist")
            UserGameExes = ExtractStringArray(json, "UserGameExes")
        End Sub

        Private Function BuildJson() As String
            Dim sb As New StringBuilder()
            sb.AppendLine("{")
            sb.Append("  ""MinVramMB"": ").Append(MinVramMB.ToString("0.###", CultureInfo.InvariantCulture)).AppendLine(",")
            sb.Append("  ""MinRamMB"": ").Append(MinRamMB.ToString("0.###", CultureInfo.InvariantCulture)).AppendLine(",")
            sb.Append("  ""MinCpuPercent"": ").Append(MinCpuPercent.ToString("0.###", CultureInfo.InvariantCulture)).AppendLine(",")
            sb.Append("  ""LastScanMode"": ").Append(CInt(LastScanMode).ToString(CultureInfo.InvariantCulture)).AppendLine(",")
            sb.Append("  ""AutoGameDetectEnabled"": ").Append(If(AutoGameDetectEnabled, "true", "false")).AppendLine(",")
            sb.Append("  ""AutoSessionEnabled"": ").Append(If(AutoSessionEnabled, "true", "false")).AppendLine(",")
            sb.Append("  ""QuickBoostHotkeyEnabled"": ").Append(If(QuickBoostHotkeyEnabled, "true", "false")).AppendLine(",")
            sb.Append("  ""GameAboveNormalEnabled"": ").Append(If(GameAboveNormalEnabled, "true", "false")).AppendLine(",")
            sb.Append("  ""SessionTimer1msEnabled"": ").Append(If(SessionTimer1msEnabled, "true", "false")).AppendLine(",")
            sb.Append("  ""BackgroundAffinityEnabled"": ").Append(If(BackgroundAffinityEnabled, "true", "false")).AppendLine(",")
            sb.Append("  ""UserWhitelist"": ").Append(BuildStringArrayJson(UserWhitelist)).AppendLine(",")
            sb.Append("  ""UserBlacklist"": ").Append(BuildStringArrayJson(UserBlacklist)).AppendLine(",")
            sb.Append("  ""UserGameExes"": ").Append(BuildStringArrayJson(UserGameExes)).AppendLine()
            sb.AppendLine("}")
            Return sb.ToString()
        End Function

        Private Shared Function BuildStringArrayJson(items As List(Of String)) As String
            Dim sb As New StringBuilder()
            sb.Append("[")
            If items IsNot Nothing Then
                For i As Integer = 0 To items.Count - 1
                    If i > 0 Then sb.Append(", ")
                    sb.Append("""").Append(JsonEscape(items(i))).Append("""")
                Next
            End If
            sb.Append("]")
            Return sb.ToString()
        End Function

        Private Shared Function JsonEscape(value As String) As String
            If value Is Nothing Then Return ""
            Dim sb As New StringBuilder(value.Length + 8)
            For Each ch In value
                Select Case ch
                    Case """"c
                        sb.Append("\""")
                    Case "\"c
                        sb.Append("\\")
                    Case ChrW(8)
                        sb.Append("\b")
                    Case ChrW(12)
                        sb.Append("\f")
                    Case ChrW(10)
                        sb.Append("\n")
                    Case ChrW(13)
                        sb.Append("\r")
                    Case ChrW(9)
                        sb.Append("\t")
                    Case Else
                        If AscW(ch) < 32 Then
                            sb.Append("\u").Append(AscW(ch).ToString("x4", CultureInfo.InvariantCulture))
                        Else
                            sb.Append(ch)
                        End If
                End Select
            Next
            Return sb.ToString()
        End Function

        Private Shared Function UnescapeJson(value As String) As String
            If String.IsNullOrEmpty(value) Then Return ""
            Dim sb As New StringBuilder(value.Length)
            Dim i As Integer = 0
            While i < value.Length
                Dim c = value(i)
                If c = "\"c AndAlso i + 1 < value.Length Then
                    i += 1
                    Select Case value(i)
                        Case "n"c : sb.Append(ChrW(10))
                        Case "r"c : sb.Append(ChrW(13))
                        Case "t"c : sb.Append(ChrW(9))
                        Case "b"c : sb.Append(ChrW(8))
                        Case "f"c : sb.Append(ChrW(12))
                        Case """"c : sb.Append(""""c)
                        Case "\"c : sb.Append("\"c)
                        Case Else : sb.Append(value(i))
                    End Select
                Else
                    sb.Append(c)
                End If
                i += 1
            End While
            Return sb.ToString()
        End Function

        Private Shared Function ExtractString(json As String, key As String, defaultValue As String) As String
            If String.IsNullOrEmpty(json) Then Return defaultValue
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*""((?:\\.|[^""\\])*)"""
            Dim m = Regex.Match(json, pattern)
            If Not m.Success Then Return defaultValue
            Return UnescapeJson(m.Groups(1).Value)
        End Function

        Private Shared Function ExtractBool(json As String, key As String, defaultValue As Boolean) As Boolean
            If String.IsNullOrEmpty(json) Then Return defaultValue
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*(true|false)"
            Dim m = Regex.Match(json, pattern, RegexOptions.IgnoreCase)
            If Not m.Success Then Return defaultValue
            Return m.Groups(1).Value.Equals("true", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function ExtractDouble(json As String, key As String, defaultValue As Double) As Double
            If String.IsNullOrEmpty(json) Then Return defaultValue
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*(-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)"
            Dim m = Regex.Match(json, pattern)
            If Not m.Success Then Return defaultValue
            Dim parsed As Double
            If Double.TryParse(m.Groups(1).Value, NumberStyles.Float, CultureInfo.InvariantCulture, parsed) Then Return parsed
            Return defaultValue
        End Function

        Private Shared Function ExtractInt(json As String, key As String, defaultValue As Integer) As Integer
            If String.IsNullOrEmpty(json) Then Return defaultValue
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*(-?\d+)"
            Dim m = Regex.Match(json, pattern)
            If Not m.Success Then Return defaultValue
            Dim parsed As Integer
            If Integer.TryParse(m.Groups(1).Value, NumberStyles.Integer, CultureInfo.InvariantCulture, parsed) Then Return parsed
            Return defaultValue
        End Function

        Private Shared Function ExtractStringArray(json As String, key As String) As List(Of String)
            Dim result As New List(Of String)()
            If String.IsNullOrEmpty(json) Then Return result
            Dim keyMatch = Regex.Match(json, """" & Regex.Escape(key) & """\s*:\s*\[")
            If Not keyMatch.Success Then Return result
            Dim start = keyMatch.Index + keyMatch.Length
            Dim closeIndex = json.IndexOf("]"c, start)
            If closeIndex < 0 Then Return result
            Dim content = json.Substring(start, closeIndex - start)
            For Each m As Match In Regex.Matches(content, """((?:\\.|[^""\\])*)""")
                Dim value = UnescapeJson(m.Groups(1).Value)
                Dim normalized = NormalizeProcessName(value)
                If Not String.IsNullOrEmpty(normalized) Then result.Add(normalized)
            Next
            Return result
        End Function

    End Class

End Namespace
