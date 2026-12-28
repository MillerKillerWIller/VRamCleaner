Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Security.Principal
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks
Imports Microsoft.Win32
Imports Microsoft.VisualBasic

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Reversible Game-Session-Helfer für Windows 10/11.
    ''' Schaltet nur das Energieprofil um, speichert den Ausgangszustand und stellt ihn wieder her.
    ''' Keine Registry-Schreibzugriffe, kein Loop-RAM-Trimming, keine Zwangsmaßnahmen.
    ''' </summary>
    Public Class SystemBooster
        Public Const UltimatePerformanceGuid As String = "e9a42b02-d5df-448d-aa00-03f14749eb61"
        Public Const HighPerformanceGuid As String = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"
        Public Const UnsupportedStatus As String = "Nicht unterstützt / fehlende Rechte"

        Private Const StateFileName As String = "session_state.json"
        Private Const PowerCfgTimeoutMs As Integer = 8000
        Private Const AppFolderName As String = "VRAMCleanStarLite"
        Private Const PowerPlanLogFileName As String = "power_plan.log"

        ' Sprachunabhängige GUIDs aus powercfg /query (Windows Power Settings).
        Private Const PowerSubgroupProcessor As String = "54533251-82be-4824-96c1-47b60b740d00"
        Private Const PowerSubgroupDisk As String = "0012ee47-9041-4b5d-9b77-535fba8b1442"
        Private Const PowerSubgroupSleep As String = "238c9fa8-0aad-41ed-83f4-97be242c8f20"
        Private Const PowerSubgroupPcie As String = "501a4d13-42af-4429-9fd1-a8218c268e20"
        Private Const PowerSettingProcMinState As String = "893dee8e-2bef-41e0-89c6-b55d0929964c"
        Private Const PowerSettingProcMaxState As String = "bc5038f7-23e0-4960-96da-33abaf5935ec"
        Private Const PowerSettingPerfBoostPolicy As String = "45bcc044-d885-43e2-8605-ee0ec6e96b59"
        Private Const PowerSettingDiskIdle As String = "6738e2c4-e8a5-4a42-b16a-e040e769756e"
        Private Const PowerSettingStandbyIdle As String = "29f6c1db-86da-48c5-9fdb-f2b67b1f44da"
        Private Const PowerSettingHibernateIdle As String = "9d7815a6-7ee4-497e-8888-515a05f02364"
        Private Const PowerSettingPcieAspm As String = "ee12f906-d277-404b-b6da-e5fa1a576df5"
        Private Const GuidPattern As String = "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}"

        Public Property IsSessionActive As Boolean = False
        Public Property ActiveProfileGuid As String = ""
        Public Property ActiveProfileName As String = ""
        Public Property OriginalProfileGuid As String = ""
        Public Property OriginalProfileName As String = ""
        Public Property LastMessage As String = ""
        Public Property LastSchemeAuditLog As String = ""

        Public Class BoostResult
            Public Property Success As Boolean = False
            Public Property Status As String = ""
            Public Property Message As String = ""
            Public Property ProfileName As String = ""
            Public Property OriginalProfileName As String = ""
            Public Property PowerPlanChanged As Boolean = False
        End Class

        Public Class SessionStateInfo
            Public Property Active As Boolean = False
            Public Property OriginalSchemeGuid As String = ""
            Public Property OriginalSchemeName As String = ""
            Public Property TargetSchemeGuid As String = ""
            Public Property TargetSchemeName As String = ""
            Public Property StartedAt As String = ""
            Public Property MachineName As String = ""
            Public Property TimerResolution1ms As Boolean = False
            Public Property PriorityRestores As New List(Of PriorityRestoreEntry)()
            Public Property AffinityRestores As New List(Of AffinityRestoreEntry)()
        End Class

        Public Class PriorityActionResult
            Public Property Changed As Integer = 0
            Public Property AlreadyAtTarget As Integer = 0
            Public Property Skipped As Integer = 0
            Public Property Failed As Integer = 0
            Public Property StateSaved As Boolean = True
            Public Property Message As String = ""
            Public Property Errors As New List(Of String)()
        End Class

        Public Class AffinityActionResult
            Public Property Changed As Integer = 0
            Public Property AlreadyAtTarget As Integer = 0
            Public Property Skipped As Integer = 0
            Public Property Failed As Integer = 0
            Public Property StateSaved As Boolean = True
            Public Property Message As String = ""
            Public Property Errors As New List(Of String)()
        End Class

        Public Class AffinityRestoreSummary
            Public Property Total As Integer = 0
            Public Property Restored As Integer = 0
            Public Property Skipped As Integer = 0
            Public Property Failed As Integer = 0
            Public Property Errors As New List(Of String)()
        End Class

        Public Class PriorityRestoreSummary
            Public Property Total As Integer = 0
            Public Property Restored As Integer = 0
            Public Property Skipped As Integer = 0
            Public Property Failed As Integer = 0
            Public Property Errors As New List(Of String)()
        End Class

        Private Class PriorityChangeRequest
            Public Property Pid As Integer
            Public Property NameKey As String
            Public Property TargetPriority As ProcessPriorityClass
            Public Property ActionLabel As String
        End Class

        Private Class PriorityCandidate
            Public Property Proc As Process
            Public Property Request As PriorityChangeRequest
            Public Property Entry As PriorityRestoreEntry
            Public Property IsNew As Boolean
        End Class

        Private Class AffinityCandidate
            Public Property Proc As Process
            Public Property Request As PriorityChangeRequest
            Public Property Entry As AffinityRestoreEntry
            Public Property IsNew As Boolean
        End Class

        Private Shared ReadOnly SyncRoot As New Object()

        Public Class SystemQuickStatus
            Public Property GameModeEnabled As Boolean? = Nothing
            Public Property BatterySaverEnabled As Boolean? = Nothing
            Public Property IsAdministrator As Boolean = False
            Public Property OnAcPower As Boolean? = Nothing

            Public Function ToShortString() As String
                Dim gameMode = If(GameModeEnabled.HasValue, If(GameModeEnabled.Value, "Ein", "Aus"), "Unbekannt")
                Dim saver = If(BatterySaverEnabled.HasValue, If(BatterySaverEnabled.Value, "Ein", "Aus"), "Unbekannt")
                Dim admin = If(IsAdministrator, "Ja", "Nein")
                Return String.Format(CultureInfo.InvariantCulture, "Game Mode: {0} | Energiesparen: {1} | Admin: {2}", gameMode, saver, admin)
            End Function
        End Class

        Private Class CommandResult
            Public ExitCode As Integer = -1
            Public StdOut As String = ""
            Public StdErr As String = ""
            Public TimedOut As Boolean = False
            Public ErrorMessage As String = ""
            Public ReadOnly Property Ok As Boolean
                Get
                    Return String.IsNullOrEmpty(ErrorMessage) AndAlso Not TimedOut AndAlso ExitCode = 0
                End Get
            End Property

            Public Function DescribeFailure() As String
                If Not String.IsNullOrEmpty(ErrorMessage) Then Return ErrorMessage
                If TimedOut Then Return "Zeitüberschreitung"
                Dim detail = StdErr.Trim()
                If String.IsNullOrEmpty(detail) Then detail = StdOut.Trim()
                If detail.Length > 240 Then detail = detail.Substring(0, 240)
                If String.IsNullOrEmpty(detail) Then Return "Exit-Code " & ExitCode.ToString(CultureInfo.InvariantCulture)
                Return "Exit-Code " & ExitCode.ToString(CultureInfo.InvariantCulture) & ": " & detail
            End Function
        End Class

        Private Class PowerSettingValues
            Public SubgroupGuid As String = ""
            Public HasAc As Boolean = False
            Public HasDc As Boolean = False
            Public Ac As ULong = 0UL
            Public Dc As ULong = 0UL
        End Class

        Private Class PowerSchemeEvaluation
            Public Guid As String = ""
            Public Name As String = ""
            Public QueryOk As Boolean = False
            Public ErrorText As String = ""
            Public IsMatch As Boolean = False
            Public Score As Integer = 0
            Public Reason As String = ""
        End Class

        <StructLayout(LayoutKind.Sequential)>
        Private Structure SYSTEM_POWER_STATUS
            Public ACLineStatus As Byte
            Public BatteryFlag As Byte
            Public BatteryLifePercent As Byte
            Public SystemStatusFlag As Byte
            Public BatteryLifeTime As UInteger
            Public BatteryFullLifeTime As UInteger
        End Structure

        <DllImport("kernel32.dll", SetLastError:=True)>
        Private Shared Function GetSystemPowerStatus(ByRef lpSystemPowerStatus As SYSTEM_POWER_STATUS) As <MarshalAs(UnmanagedType.Bool)> Boolean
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
                        Case "n"c
                            sb.Append(ChrW(10))
                        Case "r"c
                            sb.Append(ChrW(13))
                        Case "t"c
                            sb.Append(ChrW(9))
                        Case "b"c
                            sb.Append(ChrW(8))
                        Case "f"c
                            sb.Append(ChrW(12))
                        Case """"c
                            sb.Append(""""c)
                        Case "\"c
                            sb.Append("\"c)
                        Case Else
                            sb.Append(value(i))
                    End Select
                Else
                    sb.Append(c)
                End If
                i += 1
            End While
            Return sb.ToString()
        End Function

        Private Shared Function ExtractJsonString(json As String, key As String) As String
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*""((?:\\.|[^""\\])*)"""
            Dim m = Regex.Match(json, pattern)
            If Not m.Success Then Return ""
            Return UnescapeJson(m.Groups(1).Value)
        End Function

        Private Shared Function ExtractJsonBool(json As String, key As String) As Boolean
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*(true|false)"
            Dim m = Regex.Match(json, pattern, RegexOptions.IgnoreCase)
            If Not m.Success Then Return False
            Return m.Groups(1).Value.Equals("true", StringComparison.OrdinalIgnoreCase)
        End Function

        Private Shared Function BuildStateJson(state As SessionStateInfo) As String
            Dim sb As New StringBuilder()
            sb.AppendLine("{")
            sb.Append("  ""Active"": ").Append(If(state.Active, "true", "false")).AppendLine(",")
            sb.Append("  ""OriginalSchemeGuid"": """).Append(JsonEscape(state.OriginalSchemeGuid)).AppendLine(""",")
            sb.Append("  ""OriginalSchemeName"": """).Append(JsonEscape(state.OriginalSchemeName)).AppendLine(""",")
            sb.Append("  ""TargetSchemeGuid"": """).Append(JsonEscape(state.TargetSchemeGuid)).AppendLine(""",")
            sb.Append("  ""TargetSchemeName"": """).Append(JsonEscape(state.TargetSchemeName)).AppendLine(""",")
            sb.Append("  ""StartedAt"": """).Append(JsonEscape(state.StartedAt)).AppendLine(""",")
            sb.Append("  ""MachineName"": """).Append(JsonEscape(state.MachineName)).AppendLine(""",")
            sb.Append("  ""TimerResolution1ms"": ").Append(If(state.TimerResolution1ms, "true", "false")).AppendLine(",")
            sb.AppendLine("  ""PriorityRestores"": [")
            If state.PriorityRestores IsNot Nothing Then
                For i As Integer = 0 To state.PriorityRestores.Count - 1
                    Dim entry = state.PriorityRestores(i)
                    sb.Append("    {""Pid"": ").Append(entry.Pid.ToString(CultureInfo.InvariantCulture))
                    sb.Append(", ""NameKey"": """).Append(JsonEscape(entry.NameKey)).Append("""")
                    sb.Append(", ""OriginalPriority"": ").Append(entry.OriginalPriority.ToString(CultureInfo.InvariantCulture)).Append("}")
                    If i < state.PriorityRestores.Count - 1 Then sb.Append(",")
                    sb.AppendLine()
                Next
            End If
            sb.AppendLine("  ],")
            sb.AppendLine("  ""AffinityRestores"": [")
            If state.AffinityRestores IsNot Nothing Then
                For i As Integer = 0 To state.AffinityRestores.Count - 1
                    Dim entry = state.AffinityRestores(i)
                    sb.Append("    {""Pid"": ").Append(entry.Pid.ToString(CultureInfo.InvariantCulture))
                    sb.Append(", ""NameKey"": """).Append(JsonEscape(entry.NameKey)).Append("""")
                    sb.Append(", ""OriginalAffinity"": ").Append(entry.OriginalAffinity.ToString(CultureInfo.InvariantCulture)).Append("}")
                    If i < state.AffinityRestores.Count - 1 Then sb.Append(",")
                    sb.AppendLine()
                Next
            End If
            sb.AppendLine("  ]")
            sb.AppendLine("}")
            Return sb.ToString()
        End Function

        Private Shared Function ExtractJsonInt(json As String, key As String, defaultValue As Integer) As Integer
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*(-?\d+)"
            Dim m = Regex.Match(json, pattern)
            If Not m.Success Then Return defaultValue
            Dim value As Integer
            If Integer.TryParse(m.Groups(1).Value, NumberStyles.Integer, CultureInfo.InvariantCulture, value) Then Return value
            Return defaultValue
        End Function

        Private Shared Function ExtractPriorityRestores(json As String) As List(Of PriorityRestoreEntry)
            Dim result As New List(Of PriorityRestoreEntry)()
            If String.IsNullOrEmpty(json) Then Return result
            Try
                Dim keyMatch = Regex.Match(json, """PriorityRestores""\s*:\s*\[")
                If Not keyMatch.Success Then Return result
                Dim start = keyMatch.Index + keyMatch.Length
                Dim closeIndex = json.IndexOf("]"c, start)
                If closeIndex < 0 Then Return result
                Dim content = json.Substring(start, closeIndex - start)
                For Each m As Match In Regex.Matches(content, "\{[^{}]*\}")
                    Dim obj = m.Value
                    Dim pid = ExtractJsonInt(obj, "Pid", -1)
                    Dim nameKey = SettingsStore.NormalizeProcessName(ExtractJsonString(obj, "NameKey"))
                    Dim original = ExtractJsonInt(obj, "OriginalPriority", -1)
                    If pid > 0 AndAlso Not String.IsNullOrEmpty(nameKey) AndAlso [Enum].IsDefined(GetType(ProcessPriorityClass), original) Then
                        result.Add(New PriorityRestoreEntry With {
                            .Pid = pid,
                            .NameKey = nameKey,
                            .OriginalPriority = original
                        })
                    End If
                Next
            Catch
            End Try
            Return result
        End Function

        Private Shared Function ExtractJsonLong(json As String, key As String, defaultValue As Long) As Long
            Dim pattern = """" & Regex.Escape(key) & """\s*:\s*(-?\d+)"
            Dim m = Regex.Match(json, pattern)
            If Not m.Success Then Return defaultValue
            Dim value As Long
            If Long.TryParse(m.Groups(1).Value, NumberStyles.Integer, CultureInfo.InvariantCulture, value) Then Return value
            Return defaultValue
        End Function

        Private Shared Function ExtractAffinityRestores(json As String) As List(Of AffinityRestoreEntry)
            Dim result As New List(Of AffinityRestoreEntry)()
            If String.IsNullOrEmpty(json) Then Return result
            Try
                Dim keyMatch = Regex.Match(json, """AffinityRestores""\s*:\s*\[")
                If Not keyMatch.Success Then Return result
                Dim start = keyMatch.Index + keyMatch.Length
                Dim closeIndex = json.IndexOf("]"c, start)
                If closeIndex < 0 Then Return result
                Dim content = json.Substring(start, closeIndex - start)
                For Each m As Match In Regex.Matches(content, "\{[^{}]*\}")
                    Dim obj = m.Value
                    Dim pid = ExtractJsonInt(obj, "Pid", -1)
                    Dim nameKey = SettingsStore.NormalizeProcessName(ExtractJsonString(obj, "NameKey"))
                    Dim original = ExtractJsonLong(obj, "OriginalAffinity", 0L)
                    If pid > 0 AndAlso Not String.IsNullOrEmpty(nameKey) AndAlso original <> 0L Then
                        result.Add(New AffinityRestoreEntry With {
                            .Pid = pid,
                            .NameKey = nameKey,
                            .OriginalAffinity = original
                        })
                    End If
                Next
            Catch
            End Try
            Return result
        End Function

        Private Shared Function ParseStateJson(json As String) As SessionStateInfo
            Dim state As New SessionStateInfo()
            state.Active = ExtractJsonBool(json, "Active")
            state.OriginalSchemeGuid = ExtractJsonString(json, "OriginalSchemeGuid")
            state.OriginalSchemeName = ExtractJsonString(json, "OriginalSchemeName")
            state.TargetSchemeGuid = ExtractJsonString(json, "TargetSchemeGuid")
            state.TargetSchemeName = ExtractJsonString(json, "TargetSchemeName")
            state.StartedAt = ExtractJsonString(json, "StartedAt")
            state.MachineName = ExtractJsonString(json, "MachineName")
            state.TimerResolution1ms = ExtractJsonBool(json, "TimerResolution1ms")
            state.PriorityRestores = ExtractPriorityRestores(json)
            state.AffinityRestores = ExtractAffinityRestores(json)
            Return state
        End Function

        Private Shared Function GetStateDirectories() As List(Of String)
            Dim dirs As New List(Of String)()
            Try
                Dim localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                If Not String.IsNullOrWhiteSpace(localAppData) Then
                    dirs.Add(Path.Combine(localAppData, AppFolderName))
                End If
            Catch
            End Try
            Try
                Dim baseDir = AppDomain.CurrentDomain.BaseDirectory
                If Not String.IsNullOrWhiteSpace(baseDir) Then dirs.Add(baseDir)
            Catch
            End Try
            Return dirs
        End Function

        Private Shared Function WriteStateFile(state As SessionStateInfo) As Boolean
            Dim json = BuildStateJson(state)
            For Each stateDir As String In GetStateDirectories()
                Dim target = Path.Combine(stateDir, StateFileName)
                Dim tmp = target & ".tmp"
                Try
                    Directory.CreateDirectory(stateDir)
                    File.WriteAllText(tmp, json, New UTF8Encoding(False))
                    If File.Exists(target) Then File.Delete(target)
                    File.Move(tmp, target)
                    Return True
                Catch
                    Try
                        If File.Exists(tmp) Then File.Delete(tmp)
                    Catch
                    End Try
                End Try
            Next
            Return False
        End Function

        Private Shared Function ReadStateFile() As SessionStateInfo
            For Each stateDir As String In GetStateDirectories()
                Dim statePath = Path.Combine(stateDir, StateFileName)
                Try
                    If File.Exists(statePath) Then
                        Dim json = File.ReadAllText(statePath)
                        Return ParseStateJson(json)
                    End If
                Catch
                End Try
            Next
            Return Nothing
        End Function

        Private Shared Sub DeleteStateFiles()
            For Each stateDir As String In GetStateDirectories()
                Dim statePath = Path.Combine(stateDir, StateFileName)
                Try
                    If File.Exists(statePath) Then File.Delete(statePath)
                Catch
                End Try
            Next
        End Sub

        Private Shared Function RunProcess(fileName As String, arguments As String, timeoutMs As Integer) As CommandResult
            Dim res As New CommandResult()
            Try
                Dim psi As New ProcessStartInfo(fileName, arguments) With {
                    .UseShellExecute = False,
                    .RedirectStandardOutput = True,
                    .RedirectStandardError = True,
                    .CreateNoWindow = True,
                    .WindowStyle = ProcessWindowStyle.Hidden
                }
                Using proc As Process = Process.Start(psi)
                    If proc Is Nothing Then
                        res.ErrorMessage = "Prozess konnte nicht gestartet werden."
                        Return res
                    End If
                    Dim outTask As Task(Of String) = proc.StandardOutput.ReadToEndAsync()
                    Dim errTask As Task(Of String) = proc.StandardError.ReadToEndAsync()
                    If Not proc.WaitForExit(timeoutMs) Then
                        res.TimedOut = True
                        Try
                            proc.Kill()
                        Catch
                        End Try
                        Try
                            proc.WaitForExit(1000)
                        Catch
                        End Try
                    Else
                        res.ExitCode = proc.ExitCode
                    End If
                    Try
                        If outTask.Wait(1500) Then res.StdOut = outTask.Result
                    Catch
                    End Try
                    Try
                        If errTask.Wait(1500) Then res.StdErr = errTask.Result
                    Catch
                    End Try
                End Using
            Catch ex As Exception
                res.ErrorMessage = ex.Message
            End Try
            Return res
        End Function

        Private Shared Function RunPowerCfg(arguments As String) As CommandResult
            Dim exePath = "powercfg.exe"
            Try
                Dim systemDir = Environment.SystemDirectory
                If Not String.IsNullOrWhiteSpace(systemDir) Then
                    Dim candidate = Path.Combine(systemDir, "powercfg.exe")
                    If File.Exists(candidate) Then exePath = candidate
                End If
            Catch
            End Try
            Return RunProcess(exePath, arguments, PowerCfgTimeoutMs)
        End Function

        Private Shared Function ExtractSchemeName(output As String, guid As String) As String
            If String.IsNullOrEmpty(output) Then Return guid
            Try
                Dim matches = Regex.Matches(output, "\(([^()]*)\)")
                For i As Integer = matches.Count - 1 To 0 Step -1
                    Dim name = matches(i).Groups(1).Value.Trim()
                    If Not String.IsNullOrWhiteSpace(name) Then Return name
                Next
            Catch
            End Try
            Return guid
        End Function

        Private Shared Function GetAvailableSchemes() As Dictionary(Of String, String)
            Dim schemes As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
            Dim r = RunPowerCfg("/list")
            If Not r.Ok Then Return schemes
            Try
                For Each line In r.StdOut.Split(New Char() {ChrW(13), ChrW(10)}, StringSplitOptions.RemoveEmptyEntries)
                    Dim m = Regex.Match(line, "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s*(?:\(([^)]*)\))?")
                    If m.Success Then
                        Dim guid = m.Groups(1).Value
                        Dim name = ""
                        If m.Groups.Count > 2 AndAlso m.Groups(2).Success Then name = m.Groups(2).Value.Trim()
                        If String.IsNullOrWhiteSpace(name) Then name = guid
                        schemes(guid) = name
                    End If
                Next
            Catch
            End Try
            Return schemes
        End Function

        Public Shared Function TryGetActiveScheme(ByRef guid As String, ByRef name As String, ByRef errorText As String) As Boolean
            guid = ""
            name = ""
            errorText = ""
            Dim r = RunPowerCfg("/getactivescheme")
            If Not r.Ok Then
                errorText = r.DescribeFailure()
                Return False
            End If
            Dim m = Regex.Match(r.StdOut, "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})")
            If Not m.Success Then
                errorText = "Keine aktive Energieprofil-GUID erkannt."
                Return False
            End If
            guid = m.Groups(1).Value
            name = ExtractSchemeName(r.StdOut, guid)
            Return True
        End Function

        Private Shared Function IsTrackedPowerSettingGuid(guid As String) As Boolean
            Select Case guid
                Case PowerSettingProcMinState, PowerSettingProcMaxState, PowerSettingPerfBoostPolicy,
                     PowerSettingDiskIdle, PowerSettingStandbyIdle, PowerSettingHibernateIdle, PowerSettingPcieAspm
                    Return True
                Case Else
                    Return False
            End Select
        End Function

        Private Shared Function IsTrackedPowerSubgroupGuid(guid As String) As Boolean
            Select Case guid
                Case PowerSubgroupProcessor, PowerSubgroupDisk, PowerSubgroupSleep, PowerSubgroupPcie
                    Return True
                Case Else
                    Return False
            End Select
        End Function

        Private Shared Sub CommitPowerSetting(target As Dictionary(Of String, PowerSettingValues), settingGuid As String, subgroupGuid As String, values As List(Of ULong))
            If String.IsNullOrEmpty(settingGuid) OrElse values Is Nothing OrElse values.Count < 2 Then Return
            target(settingGuid) = New PowerSettingValues With {
                .SubgroupGuid = subgroupGuid,
                .HasAc = True,
                .HasDc = True,
                .Ac = values(values.Count - 2),
                .Dc = values(values.Count - 1)
            }
        End Sub

        ''' <summary>
        ''' Parst powercfg /query sprachunabhängig: erkannt werden nur GUIDs und 0x-Werte.
        ''' Innerhalb eines Einstellungsblocks sind die letzten beiden Hexwerte AC und DC.
        ''' </summary>
        Private Shared Function ParsePowerSchemeSettings(output As String) As Dictionary(Of String, PowerSettingValues)
            Dim result As New Dictionary(Of String, PowerSettingValues)(StringComparer.OrdinalIgnoreCase)
            If String.IsNullOrEmpty(output) Then Return result
            Dim currentSetting As String = ""
            Dim currentSubgroup As String = ""
            Dim currentValues As New List(Of ULong)()
            For Each rawLine As String In output.Split(New Char() {ChrW(13), ChrW(10)}, StringSplitOptions.None)
                Dim line = rawLine.Trim()
                If line.Length = 0 Then Continue For
                Dim gm = Regex.Match(line, GuidPattern)
                If gm.Success Then
                    Dim candidate = gm.Value.ToLowerInvariant()
                    If IsTrackedPowerSettingGuid(candidate) Then
                        CommitPowerSetting(result, currentSetting, currentSubgroup, currentValues)
                        currentSetting = candidate
                        currentValues.Clear()
                    Else
                        CommitPowerSetting(result, currentSetting, currentSubgroup, currentValues)
                        currentSetting = ""
                        currentValues.Clear()
                        If IsTrackedPowerSubgroupGuid(candidate) Then currentSubgroup = candidate
                    End If
                    Continue For
                End If
                If currentSetting <> "" Then
                    Dim vm = Regex.Match(line, "0x([0-9a-fA-F]{1,16})")
                    If vm.Success Then
                        Dim parsed As ULong
                        If ULong.TryParse(vm.Groups(1).Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, parsed) Then
                            currentValues.Add(parsed)
                        End If
                    End If
                End If
            Next
            CommitPowerSetting(result, currentSetting, currentSubgroup, currentValues)
            Return result
        End Function

        Private Shared Function TryGetSettingAc(settings As Dictionary(Of String, PowerSettingValues), settingGuid As String, expectedSubgroup As String, ByRef value As ULong) As Boolean
            value = 0UL
            If settings Is Nothing Then Return False
            Dim info As PowerSettingValues = Nothing
            If Not settings.TryGetValue(settingGuid, info) OrElse info Is Nothing OrElse Not info.HasAc Then Return False
            If Not String.Equals(info.SubgroupGuid, expectedSubgroup, StringComparison.OrdinalIgnoreCase) Then Return False
            value = info.Ac
            Return True
        End Function

        Private Shared Function PowerValueText(hasValue As Boolean, value As ULong) As String
            If Not hasValue Then Return "fehlt"
            Return value.ToString(CultureInfo.InvariantCulture)
        End Function

        Private Shared Function EvaluatePowerSchemeOutput(guid As String, name As String, output As String) As PowerSchemeEvaluation
            Dim ev As New PowerSchemeEvaluation With {
                .Guid = guid,
                .Name = name,
                .QueryOk = True
            }
            Dim settings = ParsePowerSchemeSettings(output)
            Dim minVal As ULong = 0UL, maxVal As ULong = 0UL
            Dim diskVal As ULong = 0UL, standbyVal As ULong = 0UL, hibernateVal As ULong = 0UL
            Dim aspmVal As ULong = 0UL, boostVal As ULong = 0UL
            Dim hasMin = TryGetSettingAc(settings, PowerSettingProcMinState, PowerSubgroupProcessor, minVal)
            Dim hasMax = TryGetSettingAc(settings, PowerSettingProcMaxState, PowerSubgroupProcessor, maxVal)
            Dim hasDisk = TryGetSettingAc(settings, PowerSettingDiskIdle, PowerSubgroupDisk, diskVal)
            Dim hasStandby = TryGetSettingAc(settings, PowerSettingStandbyIdle, PowerSubgroupSleep, standbyVal)
            Dim hasHibernate = TryGetSettingAc(settings, PowerSettingHibernateIdle, PowerSubgroupSleep, hibernateVal)
            Dim hasAspm = TryGetSettingAc(settings, PowerSettingPcieAspm, PowerSubgroupPcie, aspmVal)
            Dim hasBoost = TryGetSettingAc(settings, PowerSettingPerfBoostPolicy, PowerSubgroupProcessor, boostVal)

            If settings.Count = 0 OrElse Not hasMin OrElse Not hasMax Then
                ev.QueryOk = False
                ev.ErrorText = If(settings.Count = 0, "keine bekannten Leistungsparameter erkannt", "CPU-Min/Max-Leistungszustand nicht lesbar")
                ev.Reason = "Abfrage unvollständig: " & ev.ErrorText & "; kein Match, kein Duplikat-Fallback"
                Return ev
            End If

            Dim coreOk = hasMin AndAlso hasMax AndAlso minVal = 100UL AndAlso maxVal = 100UL
            Dim support As Integer = 0
            Dim details As New List(Of String)()
            details.Add("CPU-Min/Max AC=" & PowerValueText(hasMin, minVal) & "/" & PowerValueText(hasMax, maxVal) & If(coreOk, " [OK]", " [erforderlich 100/100]"))

            If hasDisk AndAlso diskVal = 0UL Then
                support += 1
                details.Add("Disk-Idle AC=0 [OK]")
            Else
                details.Add("Disk-Idle AC=" & PowerValueText(hasDisk, diskVal) & " [nicht 0]")
            End If
            If hasStandby AndAlso standbyVal = 0UL Then
                support += 1
                details.Add("Standby-Idle AC=0 [OK]")
            Else
                details.Add("Standby-Idle AC=" & PowerValueText(hasStandby, standbyVal) & " [nicht 0]")
            End If
            If hasHibernate AndAlso hibernateVal = 0UL Then
                support += 1
                details.Add("Hibernate-Idle AC=0 [OK]")
            Else
                details.Add("Hibernate-Idle AC=" & PowerValueText(hasHibernate, hibernateVal) & " [nicht 0]")
            End If
            If hasAspm AndAlso aspmVal = 0UL Then
                support += 1
                details.Add("PCIe-ASPM AC=0 [OK]")
            Else
                details.Add("PCIe-ASPM AC=" & PowerValueText(hasAspm, aspmVal) & " [nicht 0]")
            End If
            If hasBoost AndAlso boostVal >= 100UL Then
                support += 1
                details.Add("Boost-Policy AC=" & PowerValueText(hasBoost, boostVal) & " [OK, >=100]")
            Else
                details.Add("Boost-Policy AC=" & PowerValueText(hasBoost, boostVal) & " [nicht >=100]")
            End If

            ev.Score = support
            ev.IsMatch = coreOk AndAlso support >= 2
            ev.Reason = String.Join("; ", details.ToArray()) &
                "; Kern=" & If(coreOk, "OK", "NEIN") &
                ", Zusatz=" & support.ToString(CultureInfo.InvariantCulture) & "/5, " &
                If(ev.IsMatch, "MATCH", "kein Match")
            Return ev
        End Function

        Private Shared Function QueryPowerScheme(guid As String, name As String) As PowerSchemeEvaluation
            Dim ev As New PowerSchemeEvaluation With {
                .Guid = guid,
                .Name = name
            }
            Dim parsedGuid As Guid
            If Not System.Guid.TryParse(guid, parsedGuid) Then
                ev.ErrorText = "ungültige GUID"
                ev.Reason = "Abfrage nicht möglich: ungültige GUID"
                Return ev
            End If
            Dim r = RunPowerCfg("/query " & parsedGuid.ToString("D"))
            If Not r.Ok Then
                ev.ErrorText = r.DescribeFailure()
                ev.Reason = "Abfrage fehlgeschlagen: " & ev.ErrorText
                Return ev
            End If
            Return EvaluatePowerSchemeOutput(guid, name, r.StdOut)
        End Function

        Private Shared Function SchemePreferenceRank(guid As String) As Integer
            If String.Equals(guid, UltimatePerformanceGuid, StringComparison.OrdinalIgnoreCase) Then Return 0
            If String.Equals(guid, HighPerformanceGuid, StringComparison.OrdinalIgnoreCase) Then Return 1
            Return 2
        End Function

        Private Shared Function GetFallbackSchemeDisplayName(guid As String) As String
            If String.Equals(guid, UltimatePerformanceGuid, StringComparison.OrdinalIgnoreCase) Then Return "Ultimative Leistung"
            If String.Equals(guid, HighPerformanceGuid, StringComparison.OrdinalIgnoreCase) Then Return "Höchstleistung"
            Return guid
        End Function

        Private Shared Function ExtractUnseenSchemeGuid(output As String, seen As HashSet(Of String)) As String
            If String.IsNullOrEmpty(output) Then Return ""
            For Each m As Match In Regex.Matches(output, GuidPattern)
                Dim g = m.Value
                If g.Equals(UltimatePerformanceGuid, StringComparison.OrdinalIgnoreCase) Then Continue For
                If seen Is Nothing OrElse Not seen.Contains(g) Then Return g
            Next
            Return ""
        End Function

        Private Shared Function BuildPowerPlanAudit(activeGuid As String, activeName As String, evaluations As List(Of PowerSchemeEvaluation), decision As String) As String
            Dim sb As New StringBuilder()
            sb.AppendLine("Energieprofil-Prüfung (StartSession):")
            sb.AppendLine("  Aktiv: " & activeGuid & " (" & activeName & ")")
            For Each ev In evaluations
                Dim displayName = If(String.IsNullOrWhiteSpace(ev.Name), "?", ev.Name)
                sb.AppendLine("  Geprüft " & ev.Guid & " (" & displayName & "): " & If(ev.IsMatch, "MATCH", "kein Match") & " | " & ev.Reason)
            Next
            sb.AppendLine("  Entscheidung: " & decision)
            Return sb.ToString()
        End Function

        Private Shared Sub WritePowerPlanAuditLog(text As String)
            If String.IsNullOrWhiteSpace(text) Then Exit Sub
            Dim entry = "[" & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) & "]" & Environment.NewLine &
                        text.TrimEnd() & Environment.NewLine &
                        New String("-"c, 72) & Environment.NewLine
            For Each stateDir As String In GetStateDirectories()
                Try
                    Directory.CreateDirectory(stateDir)
                    File.AppendAllText(Path.Combine(stateDir, PowerPlanLogFileName), entry, New UTF8Encoding(False))
                    Return
                Catch
                End Try
            Next
        End Sub

        Private Shared Function ApplyScheme(schemeGuid As String, profileName As String) As BoostResult
            Dim parsed As Guid
            If Not Guid.TryParse(schemeGuid, parsed) Then
                Return New BoostResult With {
                    .Success = False,
                    .Status = "Fehler",
                    .Message = "Ungültige Energieprofil-GUID: " & If(schemeGuid, "")
                }
            End If
            Dim r = RunPowerCfg("/setactive " & parsed.ToString("D"))
            If Not r.Ok Then
                Return New BoostResult With {
                    .Success = False,
                    .Status = UnsupportedStatus,
                    .Message = UnsupportedStatus & ": powercfg /setactive fehlgeschlagen (" & r.DescribeFailure() & ").",
                    .ProfileName = profileName
                }
            End If
            Return New BoostResult With {
                .Success = True,
                .Status = "Aktiv",
                .Message = "Energieprofil aktiv: " & profileName,
                .ProfileName = profileName
            }
        End Function

        Private Function Fail(status As String, message As String) As BoostResult
            LastMessage = message
            Return New BoostResult With {
                .Success = False,
                .Status = status,
                .Message = message
            }
        End Function

        Public Function StartSession(Optional settings As SettingsStore = Nothing) As BoostResult
            SyncLock SyncRoot
                Return StartSessionCore(settings)
            End SyncLock
        End Function

        Private Function StartSessionCore(Optional settings As SettingsStore = Nothing) As BoostResult
            If IsSessionActive Then
                Dim activeMsg = "Game-Session ist bereits aktiv (" & ActiveProfileName & ")."
                LastMessage = activeMsg
                Return New BoostResult With {
                    .Success = True,
                    .Status = "Aktiv",
                    .Message = activeMsg,
                    .ProfileName = ActiveProfileName,
                    .OriginalProfileName = OriginalProfileName
                }
            End If

            Dim activeGuid = ""
            Dim activeName = ""
            Dim activeErr = ""
            If Not TryGetActiveScheme(activeGuid, activeName, activeErr) Then
                Return Fail(UnsupportedStatus, UnsupportedStatus & ": aktuelles Energieprofil nicht lesbar (" & activeErr & ").")
            End If

            Dim schemes = GetAvailableSchemes()
            If schemes.Count = 0 Then
                Return Fail(UnsupportedStatus, UnsupportedStatus & ": powercfg /list lieferte keine verfügbaren Energieprofile (z. B. Modern Standby oder fehlende Rechte).")
            End If

            ' Alle vorhandenen Profile über ihre echten Einstellungen prüfen, nie blind nach Namen.
            Dim evaluations As New List(Of PowerSchemeEvaluation)()
            Dim activeEval = QueryPowerScheme(activeGuid, activeName)
            evaluations.Add(activeEval)
            For Each kvp In schemes
                If Not String.Equals(kvp.Key, activeGuid, StringComparison.OrdinalIgnoreCase) Then
                    evaluations.Add(QueryPowerScheme(kvp.Key, kvp.Value))
                End If
            Next

            Dim targetGuid = ""
            Dim targetName = ""
            Dim targetUnchanged As Boolean = False
            Dim createdFallback As Boolean = False
            Dim decision As String = ""
            Dim chosen As PowerSchemeEvaluation = Nothing

            If activeEval.IsMatch Then
                chosen = activeEval
                targetGuid = activeGuid
                targetName = activeName
                targetUnchanged = True
                decision = "Aktives Profil " & activeGuid & " erfüllt die Leistungskriterien; keine Änderung, kein neues Profil, kein Duplikat erstellt."
            Else
                Dim bestScore As Integer = -1
                Dim bestRank As Integer = Integer.MaxValue
                For Each ev In evaluations
                    If String.Equals(ev.Guid, activeGuid, StringComparison.OrdinalIgnoreCase) Then Continue For
                    If Not ev.IsMatch Then Continue For
                    Dim rank = SchemePreferenceRank(ev.Guid)
                    If ev.Score > bestScore OrElse (ev.Score = bestScore AndAlso rank < bestRank) Then
                        chosen = ev
                        bestScore = ev.Score
                        bestRank = rank
                    End If
                Next
                If chosen IsNot Nothing Then
                    targetGuid = chosen.Guid
                    targetName = chosen.Name
                    If String.IsNullOrWhiteSpace(targetName) OrElse String.Equals(targetName, targetGuid, StringComparison.OrdinalIgnoreCase) Then
                        targetName = GetFallbackSchemeDisplayName(targetGuid)
                    End If
                    decision = "Bestehendes Profil " & targetGuid & " (" & targetName & ") erfüllt die Leistungskriterien; Aktivierung per /setactive, kein neues Profil, kein Duplikat erstellt."
                End If
            End If

            If String.IsNullOrEmpty(targetGuid) Then
                Dim allQueriesOk As Boolean = True
                For Each ev In evaluations
                    If Not ev.QueryOk Then
                        allQueriesOk = False
                        Exit For
                    End If
                Next
                If Not allQueriesOk Then
                    decision = "Mindestens ein vorhandenes Profil war nicht lesbar; kein neues Profil erstellt (kein blindes Duplikat)."
                    LastSchemeAuditLog = BuildPowerPlanAudit(activeGuid, activeName, evaluations, decision)
                    WritePowerPlanAuditLog(LastSchemeAuditLog)
                    Return Fail(UnsupportedStatus, UnsupportedStatus & ": Energieprofil-Einstellungen nicht vollständig lesbar; kein neues Profil erstellt. Details: " & PowerPlanLogFileName)
                End If

                ' Einmaliges Fallback nur, wenn kein vorhandenes Profil die Kriterien erfüllt.
                Dim seenBefore As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
                For Each kvp In schemes
                    seenBefore.Add(kvp.Key)
                Next
                Dim rDup = RunPowerCfg("/duplicatescheme " & UltimatePerformanceGuid)
                If Not rDup.Ok Then
                    decision = "Kein passendes bestehendes Profil; einmaliges /duplicatescheme fehlgeschlagen: " & rDup.DescribeFailure()
                    LastSchemeAuditLog = BuildPowerPlanAudit(activeGuid, activeName, evaluations, decision)
                    WritePowerPlanAuditLog(LastSchemeAuditLog)
                    Return Fail(UnsupportedStatus, UnsupportedStatus & ": kein passendes Energieprofil und /duplicatescheme fehlgeschlagen (" & rDup.DescribeFailure() & ").")
                End If

                Dim newGuid = ""
                Dim newName = ""
                For Each kvp In GetAvailableSchemes()
                    If Not seenBefore.Contains(kvp.Key) Then
                        newGuid = kvp.Key
                        newName = kvp.Value
                        Exit For
                    End If
                Next
                If String.IsNullOrEmpty(newGuid) Then
                    newGuid = ExtractUnseenSchemeGuid(rDup.StdOut, seenBefore)
                End If
                If String.IsNullOrEmpty(newGuid) Then
                    decision = "Einmaliges /duplicatescheme lief, aber neue Profil-GUID war nicht erkennbar; kein Wechsel."
                    LastSchemeAuditLog = BuildPowerPlanAudit(activeGuid, activeName, evaluations, decision)
                    WritePowerPlanAuditLog(LastSchemeAuditLog)
                    Return Fail("Fehler", "powercfg /duplicatescheme lief, aber die neue Profil-GUID war nicht erkennbar; Profil wurde nicht aktiviert. Details: " & PowerPlanLogFileName)
                End If
                If String.IsNullOrWhiteSpace(newName) OrElse String.Equals(newName, newGuid, StringComparison.OrdinalIgnoreCase) Then
                    newName = ExtractSchemeName(rDup.StdOut, newGuid)
                End If
                If String.IsNullOrWhiteSpace(newName) OrElse String.Equals(newName, newGuid, StringComparison.OrdinalIgnoreCase) Then
                    newName = "Ultimative Leistung"
                End If
                Dim newEval = QueryPowerScheme(newGuid, newName)
                evaluations.Add(newEval)
                If Not newEval.IsMatch Then
                    decision = "Einmaliges /duplicatescheme erstellte " & newGuid & " (" & newName & "), Kriterien aber nicht erfüllt; kein Wechsel."
                    LastSchemeAuditLog = BuildPowerPlanAudit(activeGuid, activeName, evaluations, decision)
                    WritePowerPlanAuditLog(LastSchemeAuditLog)
                    Return Fail("Fehler", "powercfg /duplicatescheme erstellte " & newGuid & ", aber die Leistungskriterien wurden nicht erfüllt; kein Wechsel. Details: " & PowerPlanLogFileName)
                End If
                chosen = newEval
                targetGuid = newGuid
                targetName = newName
                createdFallback = True
                decision = "Kein passendes bestehendes Profil; einmalig /duplicatescheme " & UltimatePerformanceGuid & " ausgeführt -> neues Profil " & newGuid & " (" & newName & ") wird aktiviert."
            End If

            LastSchemeAuditLog = BuildPowerPlanAudit(activeGuid, activeName, evaluations, decision)
            WritePowerPlanAuditLog(LastSchemeAuditLog)

            Dim previous = ReadStateFile()
            Dim preservedPriorities As New List(Of PriorityRestoreEntry)()
            Dim preservedAffinities As New List(Of AffinityRestoreEntry)()
            If previous IsNot Nothing AndAlso previous.PriorityRestores IsNot Nothing Then
                preservedPriorities.AddRange(previous.PriorityRestores)
            End If
            If previous IsNot Nothing AndAlso previous.AffinityRestores IsNot Nothing Then
                preservedAffinities.AddRange(previous.AffinityRestores)
            End If
            Dim effectiveSettings = If(settings, SettingsStore.Load())

            Dim state As New SessionStateInfo With {
                .Active = True,
                .OriginalSchemeGuid = activeGuid,
                .OriginalSchemeName = activeName,
                .TargetSchemeGuid = targetGuid,
                .TargetSchemeName = targetName,
                .StartedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                .MachineName = Environment.MachineName,
                .PriorityRestores = preservedPriorities,
                .AffinityRestores = preservedAffinities
            }

            ' Erst Zustand persistieren, dann umschalten: bei Absturz ist die Recovery bekannt.
            If Not WriteStateFile(state) Then
                Return Fail("Fehler", "session_state.json konnte nicht geschrieben werden; Energieprofil wurde nicht umgeschaltet.")
            End If

            Dim apply As BoostResult
            If targetUnchanged Then
                ' Aktives Profil passt bereits: kein /setactive und kein neues Profil.
                apply = New BoostResult With {
                    .Success = True,
                    .Status = "Aktiv",
                    .Message = "Energieprofil unverändert: " & targetName,
                    .ProfileName = targetName
                }
            Else
                apply = ApplyScheme(targetGuid, targetName)
            End If
            If Not apply.Success Then
                If previous IsNot Nothing AndAlso (previous.Active OrElse (previous.PriorityRestores IsNot Nothing AndAlso previous.PriorityRestores.Count > 0) OrElse (previous.AffinityRestores IsNot Nothing AndAlso previous.AffinityRestores.Count > 0)) Then
                    WriteStateFile(previous)
                Else
                    DeleteStateFiles()
                End If
                apply.OriginalProfileName = activeName
                LastMessage = apply.Message
                Return apply
            End If

            IsSessionActive = True
            ActiveProfileGuid = targetGuid
            ActiveProfileName = targetName
            OriginalProfileGuid = activeGuid
            OriginalProfileName = activeName

            Dim timerMessage As String = ""
            If effectiveSettings IsNot Nothing AndAlso effectiveSettings.SessionTimer1msEnabled Then
                Dim timerOk = TimerResolutionHelper.TryActivate(timerMessage)
                If timerOk Then
                    state.TimerResolution1ms = True
                    If Not WriteStateFile(state) Then
                        timerMessage &= " (Timer-Hinweis konnte nicht gespeichert werden)"
                    End If
                End If
            End If

            Dim planMode As String
            If createdFallback Then
                planMode = "einmalig neu erstellt"
            ElseIf targetUnchanged Then
                planMode = "bestehendes aktives Profil, kein Duplikat"
            Else
                planMode = "bestehendes Profil, kein Duplikat"
            End If
            Dim msg = "Game-Session aktiv: " & targetName & " (vorher: " & activeName & "; " & planMode & ")"
            If Not String.IsNullOrEmpty(timerMessage) Then msg &= " | " & timerMessage
            LastMessage = msg
            apply.Message = msg
            apply.OriginalProfileName = activeName
            apply.PowerPlanChanged = Not targetUnchanged
            Return apply
        End Function

        Private Function BuildLiveState() As SessionStateInfo
            Dim state = ReadStateFile()
            If state Is Nothing Then state = New SessionStateInfo()
            If state.PriorityRestores Is Nothing Then state.PriorityRestores = New List(Of PriorityRestoreEntry)()
            If state.AffinityRestores Is Nothing Then state.AffinityRestores = New List(Of AffinityRestoreEntry)()
            state.Active = True
            state.OriginalSchemeGuid = OriginalProfileGuid
            state.OriginalSchemeName = OriginalProfileName
            state.TargetSchemeGuid = ActiveProfileGuid
            state.TargetSchemeName = ActiveProfileName
            If String.IsNullOrEmpty(state.StartedAt) Then state.StartedAt = DateTime.Now.ToString("o", CultureInfo.InvariantCulture)
            If String.IsNullOrEmpty(state.MachineName) Then state.MachineName = Environment.MachineName
            Return state
        End Function

        Private Function GetStateForUpdate() As SessionStateInfo
            If IsSessionActive Then Return BuildLiveState()
            Dim state = ReadStateFile()
            If state Is Nothing Then state = New SessionStateInfo()
            If state.PriorityRestores Is Nothing Then state.PriorityRestores = New List(Of PriorityRestoreEntry)()
            If state.AffinityRestores Is Nothing Then state.AffinityRestores = New List(Of AffinityRestoreEntry)()
            Return state
        End Function

        Private Shared Function PersistState(state As SessionStateInfo) As Boolean
            If state Is Nothing Then Return False
            Dim hasPriorities = state.PriorityRestores IsNot Nothing AndAlso state.PriorityRestores.Count > 0
            Dim hasAffinities = state.AffinityRestores IsNot Nothing AndAlso state.AffinityRestores.Count > 0
            If Not state.Active AndAlso Not hasPriorities AndAlso Not hasAffinities Then
                DeleteStateFiles()
                Return True
            End If
            Return WriteStateFile(state)
        End Function

        Private Shared Function SafeProcessName(proc As Process) As String
            Try
                Return proc.ProcessName
            Catch
                Return ""
            End Try
        End Function

        Private Shared Function FindPriorityEntry(list As List(Of PriorityRestoreEntry), pid As Integer, nameKey As String) As PriorityRestoreEntry
            If list Is Nothing Then Return Nothing
            For Each entry In list
                If entry.Pid = pid AndAlso String.Equals(entry.NameKey, nameKey, StringComparison.OrdinalIgnoreCase) Then Return entry
            Next
            Return Nothing
        End Function

        Private Shared Function RestorePriorityEntries(entries As List(Of PriorityRestoreEntry)) As PriorityRestoreSummary
            Dim summary As New PriorityRestoreSummary()
            If entries Is Nothing Then Return summary
            For Each entry In entries
                summary.Total += 1
                Dim proc As Process = Nothing
                Try
                    proc = Process.GetProcessById(entry.Pid)
                    Dim currentKey = SettingsStore.NormalizeProcessName(SafeProcessName(proc))
                    If Not String.IsNullOrEmpty(entry.NameKey) AndAlso Not String.Equals(entry.NameKey, currentKey, StringComparison.OrdinalIgnoreCase) Then
                        summary.Skipped += 1
                        Continue For
                    End If
                    If Not [Enum].IsDefined(GetType(ProcessPriorityClass), entry.OriginalPriority) Then
                        summary.Skipped += 1
                        Continue For
                    End If
                    Dim original = DirectCast([Enum].ToObject(GetType(ProcessPriorityClass), entry.OriginalPriority), ProcessPriorityClass)
                    If proc.PriorityClass <> original Then proc.PriorityClass = original
                    summary.Restored += 1
                Catch ex As ArgumentException
                    summary.Skipped += 1
                Catch ex As InvalidOperationException
                    summary.Skipped += 1
                Catch ex As System.ComponentModel.Win32Exception
                    summary.Failed += 1
                    summary.Errors.Add(String.Format("{0} (PID {1}): {2}", entry.NameKey, entry.Pid, ex.Message))
                Catch ex As Exception
                    summary.Failed += 1
                    summary.Errors.Add(String.Format("{0} (PID {1}): {2}", entry.NameKey, entry.Pid, ex.Message))
                Finally
                    If proc IsNot Nothing Then proc.Dispose()
                End Try
            Next
            Return summary
        End Function

        Private Shared Function FindAffinityEntry(list As List(Of AffinityRestoreEntry), pid As Integer, nameKey As String) As AffinityRestoreEntry
            If list Is Nothing Then Return Nothing
            For Each entry In list
                If entry.Pid = pid AndAlso String.Equals(entry.NameKey, nameKey, StringComparison.OrdinalIgnoreCase) Then Return entry
            Next
            Return Nothing
        End Function

        Private Shared Function RestoreAffinityEntries(entries As List(Of AffinityRestoreEntry)) As AffinityRestoreSummary
            Dim summary As New AffinityRestoreSummary()
            If entries Is Nothing Then Return summary
            For Each entry In entries
                summary.Total += 1
                Dim proc As Process = Nothing
                Try
                    proc = Process.GetProcessById(entry.Pid)
                    Dim currentKey = SettingsStore.NormalizeProcessName(SafeProcessName(proc))
                    If Not String.IsNullOrEmpty(entry.NameKey) AndAlso Not String.Equals(entry.NameKey, currentKey, StringComparison.OrdinalIgnoreCase) Then
                        summary.Skipped += 1
                        Continue For
                    End If
                    If entry.OriginalAffinity = 0 Then
                        summary.Skipped += 1
                        Continue For
                    End If
                    proc.ProcessorAffinity = New IntPtr(entry.OriginalAffinity)
                    summary.Restored += 1
                Catch ex As ArgumentException
                    summary.Skipped += 1
                Catch ex As InvalidOperationException
                    summary.Skipped += 1
                Catch ex As System.ComponentModel.Win32Exception
                    summary.Failed += 1
                    summary.Errors.Add(String.Format("{0} (PID {1}): {2}", entry.NameKey, entry.Pid, ex.Message))
                Catch ex As Exception
                    summary.Failed += 1
                    summary.Errors.Add(String.Format("{0} (PID {1}): {2}", entry.NameKey, entry.Pid, ex.Message))
                Finally
                    If proc IsNot Nothing Then proc.Dispose()
                End Try
            Next
            Return summary
        End Function

        Private Function RestoreFromState(state As SessionStateInfo) As BoostResult
            If state Is Nothing Then
                Return New BoostResult With {
                    .Success = True,
                    .Status = "Keine Session",
                    .Message = "Keine gespeicherte Game-Session gefunden."
                }
            End If
            Dim hasPower = state.Active
            Dim hasPriority = state.PriorityRestores IsNot Nothing AndAlso state.PriorityRestores.Count > 0
            Dim hasAffinity = state.AffinityRestores IsNot Nothing AndAlso state.AffinityRestores.Count > 0
            If Not hasPower AndAlso Not hasPriority AndAlso Not hasAffinity Then
                Return New BoostResult With {
                    .Success = True,
                    .Status = "Keine Session",
                    .Message = "Keine gespeicherte Game-Session gefunden."
                }
            End If

            Dim powerName = ""
            If hasPower Then
                If String.IsNullOrWhiteSpace(state.OriginalSchemeGuid) Then
                    Dim invalidState = New BoostResult With {
                        .Success = False,
                        .Status = "Fehler",
                        .Message = "Gespeicherter Ausgangszustand enthält keine gültige Energieprofil-GUID."
                    }
                    LastMessage = invalidState.Message
                    Return invalidState
                End If
                Dim originalName = state.OriginalSchemeName
                If String.IsNullOrWhiteSpace(originalName) Then originalName = state.OriginalSchemeGuid
                Dim restore = ApplyScheme(state.OriginalSchemeGuid, originalName)
                If Not restore.Success Then
                    restore.Status = If(restore.Status = UnsupportedStatus, UnsupportedStatus, "Fehler")
                    restore.Message = "Wiederherstellung fehlgeschlagen: " & restore.Message
                    LastMessage = restore.Message
                    Return restore
                End If
                powerName = originalName
            End If

            Dim prio = RestorePriorityEntries(state.PriorityRestores)
            Dim aff = RestoreAffinityEntries(state.AffinityRestores)
            Dim parts As New List(Of String)()
            If hasPower Then parts.Add("Ausgangs-Energieprofil wiederhergestellt: " & powerName)
            If prio.Total > 0 Then
                parts.Add(String.Format(CultureInfo.InvariantCulture, "Prioritäten wiederhergestellt: {0}, übersprungen: {1}, Fehler: {2}",
                    prio.Restored, prio.Skipped, prio.Failed))
            End If
            If aff.Total > 0 Then
                parts.Add(String.Format(CultureInfo.InvariantCulture, "Affinität wiederhergestellt: {0}, übersprungen: {1}, Fehler: {2}",
                    aff.Restored, aff.Skipped, aff.Failed))
            End If
            Dim msg = If(parts.Count > 0, String.Join(" | ", parts), "Wiederhergestellt.")
            LastMessage = msg
            Return New BoostResult With {
                .Success = True,
                .Status = "Wiederhergestellt",
                .Message = msg,
                .ProfileName = "",
                .OriginalProfileName = If(hasPower, powerName, "")
            }
        End Function

        Public Function RestoreSession() As BoostResult
            SyncLock SyncRoot
                Dim state As SessionStateInfo = Nothing
                If IsSessionActive Then
                    state = BuildLiveState()
                Else
                    state = ReadStateFile()
                End If

                Dim hasPower = state IsNot Nothing AndAlso state.Active
                Dim hasPriority = state IsNot Nothing AndAlso state.PriorityRestores IsNot Nothing AndAlso state.PriorityRestores.Count > 0
                Dim hasAffinity = state IsNot Nothing AndAlso state.AffinityRestores IsNot Nothing AndAlso state.AffinityRestores.Count > 0
                If state Is Nothing OrElse (Not hasPower AndAlso Not hasPriority AndAlso Not hasAffinity) Then
                    DeleteStateFiles()
                    Dim msg = "Keine aktive Game-Session vorhanden."
                    LastMessage = msg
                    Return New BoostResult With {
                        .Success = True,
                        .Status = "Keine Session",
                        .Message = msg
                    }
                End If

                Dim restore = RestoreFromState(state)
                If restore.Success Then
                    IsSessionActive = False
                    ActiveProfileGuid = ""
                    ActiveProfileName = ""
                    OriginalProfileGuid = ""
                    OriginalProfileName = ""
                    Dim timerMsg As String = ""
                    TimerResolutionHelper.TryDeactivate(timerMsg)
                    If Not String.IsNullOrEmpty(timerMsg) Then restore.Message &= " | " & timerMsg
                    DeleteStateFiles()
                End If
                LastMessage = restore.Message
                Return restore
            End SyncLock
        End Function

        Public Function RecoverStaleSession() As BoostResult
            SyncLock SyncRoot
                If IsSessionActive Then
                    Return New BoostResult With {
                        .Success = True,
                        .Status = "Aktiv",
                        .Message = "Game-Session bereits aktiv."
                    }
                End If

                Dim state = ReadStateFile()
                Dim hasPower = state IsNot Nothing AndAlso state.Active
                Dim hasPriority = state IsNot Nothing AndAlso state.PriorityRestores IsNot Nothing AndAlso state.PriorityRestores.Count > 0
                Dim hasAffinity = state IsNot Nothing AndAlso state.AffinityRestores IsNot Nothing AndAlso state.AffinityRestores.Count > 0
                If state Is Nothing OrElse (Not hasPower AndAlso Not hasPriority AndAlso Not hasAffinity) Then
                    DeleteStateFiles()
                    Return New BoostResult With {
                        .Success = True,
                        .Status = "Keine Session",
                        .Message = "Keine offene Boost-Session aus einem früheren Lauf gefunden."
                    }
                End If

                Dim restore = RestoreFromState(state)
                If restore.Success Then
                    If hasPower Then
                        restore.Status = "Wiederhergestellt (Absturz-Session)"
                    ElseIf hasPriority AndAlso hasAffinity Then
                        restore.Status = "Wiederhergestellt (Prioritäten/Affinität)"
                    ElseIf hasAffinity Then
                        restore.Status = "Wiederhergestellt (Affinität)"
                    Else
                        restore.Status = "Wiederhergestellt (Prioritäten)"
                    End If
                    Dim recoveryHint = ""
                    If state.TimerResolution1ms Then
                        recoveryHint = " | Hinweis: 1-ms-Timer war im vorherigen Lauf aktiv; Windows hat die Anforderung beim Prozessende freigegeben."
                    End If
                    Dim timerMsg As String = ""
                    TimerResolutionHelper.TryDeactivate(timerMsg)
                    If Not String.IsNullOrEmpty(timerMsg) Then recoveryHint &= " | " & timerMsg
                    restore.Message = "Offene Boost-Session wiederhergestellt: " & restore.Message & recoveryHint
                    DeleteStateFiles()
                End If
                LastMessage = restore.Message
                Return restore
            End SyncLock
        End Function

        Private Function ApplyPriorityChanges(requests As List(Of PriorityChangeRequest), verb As String) As PriorityActionResult
            Dim res As New PriorityActionResult()
            If requests Is Nothing OrElse requests.Count = 0 Then
                res.Message = "Keine passenden Prozesse gefunden."
                Return res
            End If

            Dim state = GetStateForUpdate()
            If state.PriorityRestores Is Nothing Then state.PriorityRestores = New List(Of PriorityRestoreEntry)()
            Dim candidates As New List(Of PriorityCandidate)()
            Dim newEntries As New List(Of PriorityRestoreEntry)()
            Dim seen As New HashSet(Of Integer)()
            Dim currentPid = Process.GetCurrentProcess().Id

            For Each req In requests
                If req Is Nothing OrElse req.Pid <= 0 Then Continue For
                If req.Pid = currentPid Then
                    res.Skipped += 1
                    Continue For
                End If
                If Not seen.Add(req.Pid) Then
                    res.Skipped += 1
                    Continue For
                End If
                Dim proc As Process = Nothing
                Try
                    proc = Process.GetProcessById(req.Pid)
                    Dim currentKey = SettingsStore.NormalizeProcessName(SafeProcessName(proc))
                    If Not String.IsNullOrEmpty(req.NameKey) AndAlso Not String.Equals(req.NameKey, currentKey, StringComparison.OrdinalIgnoreCase) Then
                        res.Skipped += 1
                        proc.Dispose()
                        Continue For
                    End If
                    Dim current As ProcessPriorityClass = proc.PriorityClass
                    If req.TargetPriority = ProcessPriorityClass.BelowNormal Then
                        If current = ProcessPriorityClass.Idle OrElse current = ProcessPriorityClass.BelowNormal Then
                            res.AlreadyAtTarget += 1
                            proc.Dispose()
                            Continue For
                        End If
                    ElseIf req.TargetPriority = ProcessPriorityClass.AboveNormal Then
                        If current = ProcessPriorityClass.AboveNormal OrElse current = ProcessPriorityClass.High OrElse current = ProcessPriorityClass.RealTime Then
                            res.AlreadyAtTarget += 1
                            proc.Dispose()
                            Continue For
                        End If
                    End If
                    Dim entry = FindPriorityEntry(state.PriorityRestores, req.Pid, currentKey)
                    Dim isNew As Boolean = False
                    If entry Is Nothing Then
                        entry = New PriorityRestoreEntry With {
                            .Pid = req.Pid,
                            .NameKey = If(String.IsNullOrEmpty(currentKey), req.NameKey, currentKey),
                            .OriginalPriority = CInt(current)
                        }
                        state.PriorityRestores.Add(entry)
                        newEntries.Add(entry)
                        isNew = True
                    End If
                    candidates.Add(New PriorityCandidate With {
                        .Proc = proc,
                        .Request = req,
                        .Entry = entry,
                        .IsNew = isNew
                    })
                Catch ex As ArgumentException
                    res.Skipped += 1
                    If proc IsNot Nothing Then proc.Dispose()
                Catch ex As InvalidOperationException
                    res.Skipped += 1
                    If proc IsNot Nothing Then proc.Dispose()
                Catch ex As System.ComponentModel.Win32Exception
                    res.Failed += 1
                    res.Errors.Add(String.Format("{0} (PID {1}): {2}", If(req.NameKey, "?"), req.Pid, ex.Message))
                    If proc IsNot Nothing Then proc.Dispose()
                Catch ex As Exception
                    res.Failed += 1
                    res.Errors.Add(String.Format("{0} (PID {1}): {2}", If(req.NameKey, "?"), req.Pid, ex.Message))
                    If proc IsNot Nothing Then proc.Dispose()
                End Try
            Next

            If candidates.Count = 0 Then
                res.Message = String.Format(CultureInfo.InvariantCulture, "{0}: 0, bereits am Ziel: {1}, übersprungen: {2}, Fehler: {3}",
                    verb, res.AlreadyAtTarget, res.Skipped, res.Failed)
                Return res
            End If

            If newEntries.Count > 0 Then
                If Not PersistState(state) Then
                    For Each entry In newEntries
                        state.PriorityRestores.Remove(entry)
                    Next
                    For Each c In candidates
                        Try
                            c.Proc.Dispose()
                        Catch
                        End Try
                    Next
                    res.StateSaved = False
                    res.Failed += candidates.Count
                    res.Errors.Add("session_state.json konnte nicht geschrieben werden; Prioritäten unverändert.")
                    res.Message = "session_state.json konnte nicht geschrieben werden; Prioritäten unverändert."
                    Return res
                End If
            End If

            Dim removedEntries As Boolean = False
            For Each c In candidates
                Try
                    c.Proc.PriorityClass = c.Request.TargetPriority
                    res.Changed += 1
                Catch ex As Exception
                    res.Failed += 1
                    res.Errors.Add(String.Format("{0} (PID {1}): {2}", If(c.Request.NameKey, "?"), c.Request.Pid, ex.Message))
                    If c.IsNew Then
                        state.PriorityRestores.Remove(c.Entry)
                        removedEntries = True
                    End If
                Finally
                    Try
                        c.Proc.Dispose()
                    Catch
                    End Try
                End Try
            Next

            If removedEntries Then
                If Not PersistState(state) Then res.StateSaved = False
            End If
            res.Message = String.Format(CultureInfo.InvariantCulture, "{0}: {1}, bereits am Ziel: {2}, übersprungen: {3}, Fehler: {4}",
                verb, res.Changed, res.AlreadyAtTarget, res.Skipped, res.Failed)
            Return res
        End Function

        Public Function LowerPriorities(processes As IEnumerable(Of ProcessInfo), Optional settings As SettingsStore = Nothing) As PriorityActionResult
            SyncLock SyncRoot
                Dim effective = If(settings, SettingsStore.Load())
                Dim requests As New List(Of PriorityChangeRequest)()
                If processes IsNot Nothing Then
                    For Each p In processes
                        If p Is Nothing OrElse p.Pid <= 0 Then Continue For
                        If p.IsWhitelisted OrElse effective.IsWhitelisted(p.NameKey) Then Continue For
                        If p.Category = "Protected" OrElse Not String.IsNullOrEmpty(p.Reason) Then Continue For
                        If p.IsGameProcess OrElse p.IsUserGame OrElse effective.IsUserGame(p.NameKey) Then Continue For
                        If ProcessScanner.IsGameForSettings(p.NameKey, p.Path, effective, p.VRAM_MB) Then Continue For
                        requests.Add(New PriorityChangeRequest With {
                            .Pid = p.Pid,
                            .NameKey = p.NameKey,
                            .TargetPriority = ProcessPriorityClass.BelowNormal,
                            .ActionLabel = "senken"
                        })
                    Next
                End If
                If requests.Count = 0 Then
                    Dim none As New PriorityActionResult()
                    none.Message = "Keine passenden Hintergrundprozesse für die Prioritätssenkung gefunden."
                    Return none
                End If
                Return ApplyPriorityChanges(requests, "Prioritäten gesenkt")
            End SyncLock
        End Function

        Public Function RaiseGamePriorities(Optional settings As SettingsStore = Nothing) As PriorityActionResult
            SyncLock SyncRoot
                Dim effective = If(settings, SettingsStore.Load())
                Dim games = ProcessScanner.FindRunningGames(effective)
                Dim requests As New List(Of PriorityChangeRequest)()
                For Each g In games
                    requests.Add(New PriorityChangeRequest With {
                        .Pid = g.Pid,
                        .NameKey = g.NameKey,
                        .TargetPriority = ProcessPriorityClass.AboveNormal,
                        .ActionLabel = "anheben"
                    })
                Next
                If requests.Count = 0 Then
                    Dim none As New PriorityActionResult()
                    none.Message = "Keine laufenden Spielprozesse für die optionale Prioritätsanhebung gefunden."
                    Return none
                End If
                Return ApplyPriorityChanges(requests, "Spiel-Prioritäten angehoben")
            End SyncLock
        End Function

        Public Function ApplyBackgroundAffinity(processes As IEnumerable(Of ProcessInfo), Optional settings As SettingsStore = Nothing) As AffinityActionResult
            SyncLock SyncRoot
                Dim res As New AffinityActionResult()
                Dim effective = If(settings, SettingsStore.Load())
                If Not effective.BackgroundAffinityEnabled Then
                    res.Message = "Hintergrund-Affinität ist deaktiviert."
                    Return res
                End If
                Dim coreCount = Environment.ProcessorCount
                If coreCount <= 4 Then
                    res.Message = "Affinität nicht angewendet: 4 oder weniger logische Kerne (obere Kernhälfte nicht sinnvoll nutzbar)."
                    Return res
                End If
                Dim mask = ProcessScanner.GetBackgroundAffinityMask()
                If mask = 0 Then
                    res.Message = "Affinität nicht angewendet: keine gültige Kernmaske (nur 5-64 Kerne unterstützt)."
                    Return res
                End If

                Dim state = GetStateForUpdate()
                If state.AffinityRestores Is Nothing Then state.AffinityRestores = New List(Of AffinityRestoreEntry)()
                Dim candidates As New List(Of AffinityCandidate)()
                Dim newEntries As New List(Of AffinityRestoreEntry)()
                Dim seen As New HashSet(Of Integer)()
                Dim currentPid = Process.GetCurrentProcess().Id

                If processes IsNot Nothing Then
                    For Each p In processes
                        If p Is Nothing OrElse p.Pid <= 0 Then Continue For
                        If p.Pid = currentPid OrElse ProcessScanner.IsOwnProcess(p.Pid) Then
                            res.Skipped += 1
                            Continue For
                        End If
                        If Not seen.Add(p.Pid) Then
                            res.Skipped += 1
                            Continue For
                        End If
                        If p.IsWhitelisted OrElse effective.IsWhitelisted(p.NameKey) Then
                            res.Skipped += 1
                            Continue For
                        End If
                        If p.Category = "Protected" OrElse Not String.IsNullOrEmpty(p.Reason) Then
                            res.Skipped += 1
                            Continue For
                        End If
                        If p.IsGameProcess OrElse p.IsUserGame OrElse effective.IsUserGame(p.NameKey) Then
                            res.Skipped += 1
                            Continue For
                        End If
                        If ProcessScanner.IsGameForSettings(p.NameKey, p.Path, effective, p.VRAM_MB) Then
                            res.Skipped += 1
                            Continue For
                        End If
                        If ProcessScanner.IsProtectedProcess(p.NameKey, p.Path) Then
                            res.Skipped += 1
                            Continue For
                        End If

                        Dim proc As Process = Nothing
                        Try
                            proc = Process.GetProcessById(p.Pid)
                            Dim currentKey = SettingsStore.NormalizeProcessName(SafeProcessName(proc))
                            If Not String.IsNullOrEmpty(p.NameKey) AndAlso Not String.Equals(p.NameKey, currentKey, StringComparison.OrdinalIgnoreCase) Then
                                res.Skipped += 1
                                proc.Dispose()
                                Continue For
                            End If
                            Dim currentAffinity = proc.ProcessorAffinity.ToInt64()
                            If currentAffinity = mask Then
                                res.AlreadyAtTarget += 1
                                proc.Dispose()
                                Continue For
                            End If
                            Dim entry = FindAffinityEntry(state.AffinityRestores, p.Pid, currentKey)
                            Dim isNew As Boolean = False
                            If entry Is Nothing Then
                                entry = New AffinityRestoreEntry With {
                                    .Pid = p.Pid,
                                    .NameKey = If(String.IsNullOrEmpty(currentKey), p.NameKey, currentKey),
                                    .OriginalAffinity = currentAffinity
                                }
                                state.AffinityRestores.Add(entry)
                                newEntries.Add(entry)
                                isNew = True
                            End If
                            candidates.Add(New AffinityCandidate With {
                                .Proc = proc,
                                .Request = New PriorityChangeRequest With {.Pid = p.Pid, .NameKey = entry.NameKey},
                                .Entry = entry,
                                .IsNew = isNew
                            })
                        Catch ex As ArgumentException
                            res.Skipped += 1
                            If proc IsNot Nothing Then proc.Dispose()
                        Catch ex As InvalidOperationException
                            res.Skipped += 1
                            If proc IsNot Nothing Then proc.Dispose()
                        Catch ex As System.ComponentModel.Win32Exception
                            res.Failed += 1
                            res.Errors.Add(String.Format("{0} (PID {1}): {2}", p.NameKey, p.Pid, ex.Message))
                            If proc IsNot Nothing Then proc.Dispose()
                        Catch ex As Exception
                            res.Failed += 1
                            res.Errors.Add(String.Format("{0} (PID {1}): {2}", p.NameKey, p.Pid, ex.Message))
                            If proc IsNot Nothing Then proc.Dispose()
                        End Try
                    Next
                End If

                If candidates.Count = 0 Then
                    res.Message = String.Format(CultureInfo.InvariantCulture, "Affinität: 0, bereits gesetzt: {0}, übersprungen: {1}, Fehler: {2}",
                        res.AlreadyAtTarget, res.Skipped, res.Failed)
                    Return res
                End If

                If newEntries.Count > 0 Then
                    If Not PersistState(state) Then
                        For Each entry In newEntries
                            state.AffinityRestores.Remove(entry)
                        Next
                        For Each c In candidates
                            Try
                                c.Proc.Dispose()
                            Catch
                            End Try
                        Next
                        res.StateSaved = False
                        res.Failed += candidates.Count
                        res.Errors.Add("session_state.json konnte nicht geschrieben werden; Affinität unverändert.")
                        res.Message = "session_state.json konnte nicht geschrieben werden; Affinität unverändert."
                        Return res
                    End If
                End If

                Dim dirty As Boolean = False
                For Each c In candidates
                    Try
                        c.Proc.ProcessorAffinity = New IntPtr(mask)
                        res.Changed += 1
                    Catch ex As Exception
                        res.Failed += 1
                        res.Errors.Add(String.Format("{0} (PID {1}): {2}", If(c.Request.NameKey, "?"), c.Request.Pid, ex.Message))
                        If c.IsNew Then
                            state.AffinityRestores.Remove(c.Entry)
                            dirty = True
                        End If
                    Finally
                        Try
                            c.Proc.Dispose()
                        Catch
                        End Try
                    End Try
                Next
                If dirty Then
                    If Not PersistState(state) Then res.StateSaved = False
                End If
                Dim coreLabel = (coreCount \ 2).ToString(CultureInfo.InvariantCulture) & "-" & (coreCount - 1).ToString(CultureInfo.InvariantCulture)
                res.Message = String.Format(CultureInfo.InvariantCulture, "Affinität auf obere Kerne ({0}) gesetzt: {1}, bereits gesetzt: {2}, übersprungen: {3}, Fehler: {4}",
                    coreLabel, res.Changed, res.AlreadyAtTarget, res.Skipped, res.Failed)
                Return res
            End SyncLock
        End Function

        Public Shared Function GetActivePowerPlanSummary() As String
            Try
                Dim guid = ""
                Dim name = ""
                Dim err = ""
                If TryGetActiveScheme(guid, name, err) Then
                    If String.IsNullOrWhiteSpace(name) Then name = guid
                    Return name & " [" & guid & "]"
                End If
                Return "nicht ermittelbar (" & err & ")"
            Catch ex As Exception
                Return "nicht ermittelbar (" & ex.Message & ")"
            End Try
        End Function

        Public Function GetSessionStateSnapshot() As SessionStateInfo
            If IsSessionActive Then Return BuildLiveState()
            Return ReadStateFile()
        End Function

        Public Function HasPendingSessionFile() As Boolean
            If IsSessionActive Then Return False
            Dim state = ReadStateFile()
            If state Is Nothing Then Return False
            If state.Active Then Return True
            If state.PriorityRestores IsNot Nothing AndAlso state.PriorityRestores.Count > 0 Then Return True
            Return state.AffinityRestores IsNot Nothing AndAlso state.AffinityRestores.Count > 0
        End Function

        Public Function HasPendingActiveSessionFile() As Boolean
            If IsSessionActive Then Return False
            Dim state = ReadStateFile()
            Return state IsNot Nothing AndAlso state.Active
        End Function

        Private Shared Function IsAdministrator() As Boolean
            Try
                Using identity = WindowsIdentity.GetCurrent()
                    Dim principal As New WindowsPrincipal(identity)
                    Return principal.IsInRole(WindowsBuiltInRole.Administrator)
                End Using
            Catch
                Return False
            End Try
        End Function

        Private Shared Function ReadGameModeSetting() As Boolean?
            Try
                Using key = Registry.CurrentUser.OpenSubKey("Software\Microsoft\GameBar", False)
                    If key Is Nothing Then Return Nothing
                    Dim raw = key.GetValue("AutoGameModeEnabled")
                    If raw Is Nothing Then Return Nothing
                    Dim value As Integer
                    If Integer.TryParse(raw.ToString(), value) Then Return value <> 0
                End Using
            Catch
            End Try
            Return Nothing
        End Function

        Public Function GetSystemQuickStatus() As SystemQuickStatus
            Dim status As New SystemQuickStatus()
            status.IsAdministrator = IsAdministrator()
            status.GameModeEnabled = ReadGameModeSetting()

            Try
                Dim power As New SYSTEM_POWER_STATUS()
                If GetSystemPowerStatus(power) Then
                    If power.BatteryFlag <> 128 Then
                        status.BatterySaverEnabled = ((power.SystemStatusFlag And 1) = 1)
                    End If
                    If power.ACLineStatus = 1 Then
                        status.OnAcPower = True
                    ElseIf power.ACLineStatus = 0 Then
                        status.OnAcPower = False
                    End If
                End If
            Catch
            End Try
            Return status
        End Function

        Public Function GetSessionSummaryText() As String
            If IsSessionActive Then
                Dim text = "Game-Session: AKTIV (" & ActiveProfileName & ", vorher " & OriginalProfileName & ")"
                If TimerResolutionHelper.IsActive Then text &= " | Timer 1 ms aktiv"
                Return text
            End If
            Dim state = ReadStateFile()
            If state IsNot Nothing AndAlso state.Active Then
                Return "Game-Session: offene Session gefunden (" & state.TargetSchemeName & ")"
            End If
            Dim prioCount As Integer = 0
            Dim affCount As Integer = 0
            If state IsNot Nothing Then
                If state.PriorityRestores IsNot Nothing Then prioCount = state.PriorityRestores.Count
                If state.AffinityRestores IsNot Nothing Then affCount = state.AffinityRestores.Count
            End If
            If prioCount > 0 OrElse affCount > 0 Then
                Dim parts As New List(Of String)()
                If prioCount > 0 Then parts.Add("Prioritäten gesenkt: " & prioCount.ToString(CultureInfo.InvariantCulture))
                If affCount > 0 Then parts.Add("Affinität gesetzt: " & affCount.ToString(CultureInfo.InvariantCulture))
                Return "Game-Session: inaktiv | " & String.Join(", ", parts) & " (wiederherstellbar)"
            End If
            Return "Game-Session: inaktiv"
        End Function

    End Class

End Namespace
