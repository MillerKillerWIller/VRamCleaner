Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Management
Imports System.Security.Principal
Imports System.Text
Imports System.Windows.Forms

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Rein lesende Systemdiagnose: Energieplan, Stromversorgung, Rechte, Laufwerkstypen, Overlay-Prozesse.
    ''' Keine Änderungen an System, Prozessen oder Registry.
    ''' </summary>
    Public NotInheritable Class SystemDiagnostics

        Public Shared Function BuildReport(Optional gamePaths As IEnumerable(Of String) = Nothing) As String
            Dim sb As New StringBuilder()
            sb.AppendLine("System-Diagnose (nur lesend, keine Änderungen)")
            sb.AppendLine("Zeit: " & DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
            sb.AppendLine("Aktiver Energieplan: " & GetActivePowerPlanText())
            sb.AppendLine("Stromversorgung: " & GetPowerSourceText())
            sb.AppendLine("Admin-Rechte: " & If(IsAdministrator(), "Ja", "Nein"))
            sb.AppendLine()

            Dim systemRoot = GetDriveRoot(Environment.SystemDirectory)
            sb.AppendLine("Laufwerk System (" & If(systemRoot, "?") & "): " & DescribeDrive(systemRoot))
            Dim roots = GetDistinctGameRoots(gamePaths)
            If roots.Count = 0 Then
                sb.AppendLine("Laufwerk Spielpfad: keine erkannten Spielprozesse/-pfade")
            Else
                For Each root In roots
                    sb.AppendLine("Laufwerk Spielpfad (" & root & "): " & DescribeDrive(root))
                Next
            End If
            sb.AppendLine()

            Dim overlays = GetOverlayHints()
            If overlays.Count = 0 Then
                sb.AppendLine("Overlay-/Recorder-Prozesse: keine erkannt")
            Else
                sb.AppendLine("Overlay-/Recorder-Prozesse: " & String.Join(", ", overlays))
            End If
            sb.AppendLine("Hinweis: Overlay-/Recorder-Prozesse können GPU/CPU-Last erzeugen; Diagnose beendet oder ändert nichts.")
            sb.AppendLine()
            Try
                sb.AppendLine(DxgiLiveVram.BuildDiagnosticsText())
            Catch ex As Exception
                sb.AppendLine("DXGI Live-VRAM (WDDM, nur lesend): nicht verfügbar (" & ex.Message & ") - Fallback auf bestehende GPU-Telemetrie.")
            End Try
            Return sb.ToString()
        End Function

        Private Shared Function GetActivePowerPlanText() As String
            Try
                Return SystemBooster.GetActivePowerPlanSummary()
            Catch ex As Exception
                Return "nicht ermittelbar (" & ex.Message & ")"
            End Try
        End Function

        Private Shared Function GetPowerSourceText() As String
            Try
                Dim ps = SystemInformation.PowerStatus
                Dim source As String
                Select Case ps.PowerLineStatus
                    Case PowerLineStatus.Online
                        source = "Netzbetrieb"
                    Case PowerLineStatus.Offline
                        source = "Akkubetrieb"
                    Case Else
                        source = "unbekannt"
                End Select
                Dim percent = ps.BatteryLifePercent
                If percent >= 0.0F AndAlso percent <= 1.0F Then
                    source &= String.Format(CultureInfo.InvariantCulture, " (Akku {0:F0} %)", percent * 100.0F)
                End If
                Return source
            Catch ex As Exception
                Return "nicht ermittelbar (" & ex.Message & ")"
            End Try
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

        Private Shared Function GetDistinctGameRoots(gamePaths As IEnumerable(Of String)) As List(Of String)
            Dim result As New List(Of String)()
            Try
                Dim paths As IEnumerable(Of String) = gamePaths
                If paths Is Nothing Then
                    Dim games = ProcessScanner.FindRunningGames(SettingsStore.Load())
                    paths = games.Select(Function(g) g.Path)
                End If
                For Each raw In paths
                    If String.IsNullOrWhiteSpace(raw) Then Continue For
                    Dim root = GetDriveRoot(raw)
                    If String.IsNullOrEmpty(root) Then Continue For
                    If Not result.Exists(Function(x) String.Equals(x, root, StringComparison.OrdinalIgnoreCase)) Then
                        result.Add(root)
                    End If
                Next
            Catch
            End Try
            Return result
        End Function

        Private Shared Function GetDriveRoot(path As String) As String
            Try
                If String.IsNullOrWhiteSpace(path) Then Return ""
                Dim root = System.IO.Path.GetPathRoot(path)
                If String.IsNullOrWhiteSpace(root) Then Return ""
                Return root
            Catch
                Return ""
            End Try
        End Function

        Private Shared Function DescribeDrive(root As String) As String
            If String.IsNullOrWhiteSpace(root) OrElse root.Length < 2 Then Return "unbekannt"
            Try
                Dim driveChar = Char.ToUpperInvariant(root(0))
                If Not Char.IsLetter(driveChar) Then Return "unbekannt"
                Dim driveRoot = driveChar & ":\"
                Dim info As New DriveInfo(driveRoot)
                If Not info.IsReady Then Return "nicht bereit"
                Dim letterNumber = Microsoft.VisualBasic.AscW(driveChar)
                Dim diskNumber As Integer = -1

                Using searcher As New ManagementObjectSearcher("root\Microsoft\Windows\Storage",
                    "SELECT DiskNumber, DriveLetter FROM MSFT_Partition")
                    For Each obj As ManagementBaseObject In searcher.Get()
                        Dim dl = obj("DriveLetter")
                        If dl IsNot Nothing AndAlso Not (TypeOf dl Is DBNull) Then
                            Try
                                If Convert.ToInt32(dl, CultureInfo.InvariantCulture) = letterNumber Then
                                    diskNumber = Convert.ToInt32(obj("DiskNumber"), CultureInfo.InvariantCulture)
                                    Exit For
                                End If
                            Catch
                            End Try
                        End If
                    Next
                End Using

                If diskNumber >= 0 Then
                    Using searcher As New ManagementObjectSearcher("root\Microsoft\Windows\Storage",
                        "SELECT DeviceId, FriendlyName, MediaType, BusType FROM MSFT_PhysicalDisk")
                        For Each obj As ManagementBaseObject In searcher.Get()
                            Dim deviceId = Convert.ToString(obj("DeviceId"), CultureInfo.InvariantCulture)
                            If String.Equals(deviceId, diskNumber.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase) Then
                                Dim media = Convert.ToInt32(obj("MediaType"), CultureInfo.InvariantCulture)
                                Dim bus = Convert.ToInt32(obj("BusType"), CultureInfo.InvariantCulture)
                                Return DescribeMediaType(media) & " (" & DescribeBusType(bus) & ")"
                            End If
                        Next
                    End Using
                End If
                Return "nicht näher ermittelbar (" & info.DriveType.ToString() & ")"
            Catch ex As Exception
                Return "nicht ermittelbar (" & ex.Message & ")"
            End Try
        End Function

        Private Shared Function DescribeMediaType(mediaType As Integer) As String
            Select Case mediaType
                Case 3
                    Return "HDD"
                Case 4
                    Return "SSD"
                Case 5
                    Return "SCM"
                Case Else
                    Return "Medientyp " & mediaType.ToString(CultureInfo.InvariantCulture)
            End Select
        End Function

        Private Shared Function DescribeBusType(busType As Integer) As String
            Select Case busType
                Case 7
                    Return "USB"
                Case 8
                    Return "RAID"
                Case 10
                    Return "SAS"
                Case 11
                    Return "SATA"
                Case 17
                    Return "NVMe"
                Case Else
                    Return "Bus " & busType.ToString(CultureInfo.InvariantCulture)
            End Select
        End Function

        Public Shared Function GetOverlayHints() As List(Of String)
            Dim known As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
                {"discord", "Discord"}, {"discordptb", "Discord PTB"}, {"discordcanary", "Discord Canary"},
                {"steam", "Steam"}, {"steamwebhelper", "Steam Web Helper/Overlay"},
                {"nvcontainer", "NVIDIA Container/Overlay"}, {"nvsphelper64", "NVIDIA ShadowPlay/Overlay"},
                {"nvidia share", "NVIDIA Share/Overlay"}, {"nvidia overlay", "NVIDIA Overlay"},
                {"nvidia geforce experience", "NVIDIA GeForce Experience"},
                {"radeonsoftware", "AMD Radeon Software"}, {"amdrsserv", "AMD Radeon Overlay/Service"},
                {"amdow", "AMD Overlay"}, {"amdsoftware", "AMD Software"},
                {"gamebar", "Xbox Game Bar"}, {"gamebarftserver", "Xbox Game Bar"},
                {"xboxgamebar", "Xbox Game Bar"}, {"xboxgamebarwidgets", "Xbox Game Bar Widgets"},
                {"obs", "OBS Studio"}, {"obs64", "OBS Studio (64-bit)"}, {"obs32", "OBS Studio (32-bit)"},
                {"medal", "Medal"}, {"outplayed", "Outplayed"}
            }
            Dim found As New List(Of String)()
            For Each proc As Process In Process.GetProcesses()
                Try
                    Dim key = SettingsStore.NormalizeProcessName(proc.ProcessName)
                    If Not String.IsNullOrEmpty(key) AndAlso known.ContainsKey(key) Then
                        Dim label = known(key)
                        If Not found.Contains(label) Then found.Add(label)
                    End If
                Catch
                Finally
                    Try
                        proc.Dispose()
                    Catch
                    End Try
                End Try
            Next
            found.Sort(StringComparer.OrdinalIgnoreCase)
            Return found
        End Function

    End Class

End Namespace
