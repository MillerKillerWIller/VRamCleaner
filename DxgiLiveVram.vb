Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports System.Runtime.InteropServices
Imports System.Text

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Read-only DXGI-Live-VRAM-Abfrage (WDDM) fuer Diagnose und Benchmark-Telemetrie.
    ''' Clean-Room-Neubau auf Basis der dokumentierten Windows-API-Fakten:
    ''' kein Admin, keine Registry, keine Aenderungen am System, keine externen Abhaengigkeiten.
    ''' Alle COM-Objekte werden in Finally freigegeben; Fehler werden abgefangen und
    ''' als Fallback-Text gemeldet, niemals als Exception nach aussen geworfen.
    ''' </summary>
    Public NotInheritable Class DxgiLiveVram

        Private Const DXGI_ERROR_NOT_FOUND As Integer = &H887A0002
        Private Const DXGI_ADAPTER_FLAG_SOFTWARE As UInteger = 2UI
        Private Const DXGI_MEMORY_SEGMENT_GROUP_LOCAL As Integer = 0
        Private Const DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL As Integer = 1
        Private Const MONITOR_DEFAULTTOPRIMARY As UInteger = 1UI

        <StructLayout(LayoutKind.Sequential)>
        Friend Structure POINT
            Public X As Integer
            Public Y As Integer
        End Structure

        <StructLayout(LayoutKind.Sequential)>
        Friend Structure RECT
            Public Left As Integer
            Public Top As Integer
            Public Right As Integer
            Public Bottom As Integer
        End Structure

        <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
        Friend Structure DXGI_ADAPTER_DESC1
            <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)>
            Public Description As String
            Public VendorId As UInteger
            Public DeviceId As UInteger
            Public SubSysId As UInteger
            Public Revision As UInteger
            Public DedicatedVideoMemory As UIntPtr
            Public DedicatedSystemMemory As UIntPtr
            Public SharedSystemMemory As UIntPtr
            Public AdapterLuidLowPart As UInteger
            Public AdapterLuidHighPart As Integer
            Public Flags As UInteger
        End Structure

        <StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
        Friend Structure DXGI_OUTPUT_DESC
            <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=32)>
            Public DeviceName As String
            Public DesktopCoordinates As RECT
            <MarshalAs(UnmanagedType.Bool)>
            Public AttachedToDesktop As Boolean
            Public Rotation As Integer
            Public Monitor As IntPtr
        End Structure

        <StructLayout(LayoutKind.Sequential)>
        Friend Structure DXGI_QUERY_VIDEO_MEMORY_INFO
            Public Budget As ULong
            Public CurrentUsage As ULong
            Public CurrentReservation As ULong
            Public AvailableForReservation As ULong
        End Structure

        ''' <summary>
        ''' Flattened COM-Schnittstelle IDXGIOutput (IID laut Windows SDK).
        ''' Reihenfolge: IDXGIObject (4 Slots), dann GetDesc (Slot 5 nach IUnknown).
        ''' </summary>
        <ComImport(), Guid("ae02eedb-c735-4690-8d52-5a8dc20213aa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)>
        Friend Interface IDXGIOutput
            <PreserveSig()> Function ObjectSetPrivateData() As Integer
            <PreserveSig()> Function ObjectSetPrivateDataInterface() As Integer
            <PreserveSig()> Function ObjectGetPrivateData() As Integer
            <PreserveSig()> Function ObjectGetParent() As Integer
            <PreserveSig()> Function GetDesc(ByRef desc As DXGI_OUTPUT_DESC) As Integer
        End Interface

        ''' <summary>
        ''' Flattened COM-Schnittstelle IDXGIFactory1 (IID laut Windows SDK).
        ''' Slots: IDXGIObject 4 + IDXGIFactory 5 + IDXGIFactory1 2 = 11 deklarierte Methoden.
        ''' </summary>
        <ComImport(), Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)>
        Friend Interface IDXGIFactory1
            ' IDXGIObject (4)
            <PreserveSig()> Function ObjectSetPrivateData() As Integer
            <PreserveSig()> Function ObjectSetPrivateDataInterface() As Integer
            <PreserveSig()> Function ObjectGetPrivateData() As Integer
            <PreserveSig()> Function ObjectGetParent() As Integer
            ' IDXGIFactory (5)
            <PreserveSig()> Function FactoryEnumAdapters() As Integer
            <PreserveSig()> Function FactoryMakeWindowAssociation() As Integer
            <PreserveSig()> Function FactoryGetWindowAssociation() As Integer
            <PreserveSig()> Function FactoryCreateSwapChain() As Integer
            <PreserveSig()> Function FactoryCreateSoftwareAdapter() As Integer
            ' IDXGIFactory1 (2)
            <PreserveSig()> Function EnumAdapters1(adapterIndex As UInteger, ByRef outAdapter As IDXGIAdapter1) As Integer
            <PreserveSig()> Function IsCurrent() As Integer
        End Interface

        ''' <summary>
        ''' Flattened COM-Schnittstelle IDXGIAdapter1 (IID laut Windows SDK).
        ''' Slots: IDXGIObject 4 + IDXGIAdapter 3 + IDXGIAdapter1 1 = 8 deklarierte Methoden.
        ''' </summary>
        <ComImport(), Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)>
        Friend Interface IDXGIAdapter1
            ' IDXGIObject (4)
            <PreserveSig()> Function ObjectSetPrivateData() As Integer
            <PreserveSig()> Function ObjectSetPrivateDataInterface() As Integer
            <PreserveSig()> Function ObjectGetPrivateData() As Integer
            <PreserveSig()> Function ObjectGetParent() As Integer
            ' IDXGIAdapter (3)
            <PreserveSig()> Function EnumOutputs(outputIndex As UInteger, ByRef outOutput As IDXGIOutput) As Integer
            <PreserveSig()> Function AdapterGetDesc() As Integer
            <PreserveSig()> Function AdapterCheckInterfaceSupport() As Integer
            ' IDXGIAdapter1 (1)
            <PreserveSig()> Function GetDesc1(ByRef desc As DXGI_ADAPTER_DESC1) As Integer
        End Interface

        ''' <summary>
        ''' Flattened COM-Schnittstelle IDXGIAdapter3 (IID laut Windows SDK dxgi1_4.h).
        ''' Slots: IDXGIObject 4 + IDXGIAdapter 3 + IDXGIAdapter1 1 + IDXGIAdapter2 1
        '''        + IDXGIAdapter3 6 = 15 deklarierte Methoden.
        ''' QueryVideoMemoryInfo liegt damit auf Vtable-Slot 14 (0-basiert ab IUnknown),
        ''' wird hier aber ueber sauberes COM-Interop statt manueller Offsets aufgerufen.
        ''' </summary>
        <ComImport(), Guid("645967a4-1392-4310-a798-8053ce3e93fd"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)>
        Friend Interface IDXGIAdapter3
            ' IDXGIObject (4)
            <PreserveSig()> Function ObjectSetPrivateData() As Integer
            <PreserveSig()> Function ObjectSetPrivateDataInterface() As Integer
            <PreserveSig()> Function ObjectGetPrivateData() As Integer
            <PreserveSig()> Function ObjectGetParent() As Integer
            ' IDXGIAdapter (3)
            <PreserveSig()> Function EnumOutputs(outputIndex As UInteger, ByRef outOutput As IDXGIOutput) As Integer
            <PreserveSig()> Function AdapterGetDesc() As Integer
            <PreserveSig()> Function AdapterCheckInterfaceSupport() As Integer
            ' IDXGIAdapter1 (1)
            <PreserveSig()> Function GetDesc1(ByRef desc As DXGI_ADAPTER_DESC1) As Integer
            ' IDXGIAdapter2 (1)
            <PreserveSig()> Function GetDesc2() As Integer
            ' IDXGIAdapter3 (6)
            <PreserveSig()> Function RegisterHardwareContentProtectionTeardownStatusEvent() As Integer
            <PreserveSig()> Function UnregisterHardwareContentProtectionTeardownStatus() As Integer
            <PreserveSig()> Function QueryVideoMemoryInfo(NodeIndex As UInteger, MemorySegmentGroup As Integer, ByRef MemoryInfo As DXGI_QUERY_VIDEO_MEMORY_INFO) As Integer
            <PreserveSig()> Function SetVideoMemoryReservation() As Integer
            <PreserveSig()> Function RegisterVideoMemoryBudgetChangeNotificationEvent() As Integer
            <PreserveSig()> Function UnregisterVideoMemoryBudgetChangeNotification() As Integer
        End Interface

        <DllImport("dxgi.dll", ExactSpelling:=True, PreserveSig:=True)>
        Private Shared Function CreateDXGIFactory1(ByRef riid As Guid, ByRef ppFactory As IntPtr) As Integer
        End Function

        <DllImport("user32.dll", ExactSpelling:=True)>
        Private Shared Function MonitorFromPoint(pt As POINT, flags As UInteger) As IntPtr
        End Function

        ''' <summary>
        ''' Ergebnis eines Adapters (read-only; Zahlen in Bytes, Anzeige in MB).
        ''' </summary>
        Public NotInheritable Class DxgiAdapterInfo
            Public Property AdapterName As String = ""
            Public Property VendorId As UInteger
            Public Property DeviceId As UInteger
            Public Property AdapterLuidHighPart As Integer
            Public Property AdapterLuidLowPart As UInteger
            Public Property IsSoftware As Boolean
            Public Property IsPrimaryDisplay As Boolean
            Public Property IsSelected As Boolean
            Public Property SelectionReason As String = ""
            Public Property DedicatedVideoMemoryBytes As ULong
            Public Property SharedSystemMemoryBytes As ULong
            Public Property HasLocalInfo As Boolean
            Public Property LocalBudgetBytes As ULong
            Public Property LocalUsageBytes As ULong
            Public Property LocalReservationBytes As ULong
            Public Property LocalAvailableForReservationBytes As ULong
            Public Property HasNonLocalInfo As Boolean
            Public Property NonLocalBudgetBytes As ULong
            Public Property NonLocalUsageBytes As ULong
            Public Property NonLocalReservationBytes As ULong
            Public Property NonLocalAvailableForReservationBytes As ULong

            Public ReadOnly Property LuidText As String
                Get
                    Return FormatLuid(AdapterLuidHighPart, AdapterLuidLowPart)
                End Get
            End Property
        End Class

        ''' <summary>
        ''' Gesamtergebnis der DXGI-Live-Abfrage. Success=False bedeutet: Fallback nutzen.
        ''' </summary>
        Public NotInheritable Class DxgiLiveVramResult
            Public Property Success As Boolean
            Public Property ErrorText As String = ""
            Public Property AdapterCount As Integer
            Public Property HardwareAdapterCount As Integer
            Public Property Selected As DxgiAdapterInfo
            Public Property Adapters As New List(Of DxgiAdapterInfo)()
        End Class

        ''' <summary>
        ''' Fragt DXGI read-only ab. Optional kann ein bevorzugter Adapter per LUID
        ''' (z. B. aus GPU-Prozessmetriken) vorgegeben werden.
        ''' Auswahl: LUID-Vorgabe -> einziger Adapter -> Adapter des Primaermonitors
        '''           -> Multi-GPU-Fallback groesster dedizierter Speicher -> erster Adapter.
        ''' Software-Adapter werden gemieden, solange Hardware-Adapter existieren.
        ''' </summary>
        Public Shared Function Query(Optional preferredLuidHighPart As Integer = 0, Optional preferredLuidLowPart As UInteger = 0UI, Optional hasPreferredLuid As Boolean = False) As DxgiLiveVramResult
            Dim result As New DxgiLiveVramResult()
            Dim rawFactory As IntPtr = IntPtr.Zero
            Dim factory As IDXGIFactory1 = Nothing
            Try
                Dim riid = GetType(IDXGIFactory1).GUID
                Dim hrCreate As Integer = CreateDXGIFactory1(riid, rawFactory)
                If hrCreate < 0 OrElse rawFactory = IntPtr.Zero Then
                    result.ErrorText = "CreateDXGIFactory1 fehlgeschlagen (HRESULT " & HrHex(hrCreate) & ")"
                    Return result
                End If
                factory = TryCast(Marshal.GetObjectForIUnknown(rawFactory), IDXGIFactory1)
                If factory Is Nothing Then
                    result.ErrorText = "IDXGIFactory1 konnte nicht abgefragt werden."
                    Return result
                End If

                Dim primaryMonitor As IntPtr = IntPtr.Zero
                Try
                    primaryMonitor = MonitorFromPoint(New POINT With {.X = 0, .Y = 0}, MONITOR_DEFAULTTOPRIMARY)
                Catch
                    primaryMonitor = IntPtr.Zero
                End Try

                Dim entries As New List(Of DxgiAdapterInfo)()
                Dim index As UInteger = 0UI
                While index < 64UI
                    Dim ad1 As IDXGIAdapter1 = Nothing
                    Try
                        Dim hrEnum As Integer = factory.EnumAdapters1(index, ad1)
                        If hrEnum = DXGI_ERROR_NOT_FOUND Then Exit While
                        If hrEnum < 0 Then
                            If entries.Count = 0 Then
                                result.ErrorText = "EnumAdapters1 fehlgeschlagen (HRESULT " & HrHex(hrEnum) & ")"
                                Return result
                            End If
                            Exit While
                        End If
                        If ad1 Is Nothing Then Exit While

                        Dim desc As New DXGI_ADAPTER_DESC1()
                        Dim hrDesc As Integer = ad1.GetDesc1(desc)
                        If hrDesc < 0 Then
                            index += 1UI
                            Continue While
                        End If

                        Dim entry As New DxgiAdapterInfo With {
                            .AdapterName = If(desc.Description, "").TrimEnd(Microsoft.VisualBasic.ChrW(0)),
                            .VendorId = desc.VendorId,
                            .DeviceId = desc.DeviceId,
                            .AdapterLuidHighPart = desc.AdapterLuidHighPart,
                            .AdapterLuidLowPart = desc.AdapterLuidLowPart,
                            .IsSoftware = (desc.Flags And DXGI_ADAPTER_FLAG_SOFTWARE) <> 0UI,
                            .DedicatedVideoMemoryBytes = desc.DedicatedVideoMemory.ToUInt64(),
                            .SharedSystemMemoryBytes = desc.SharedSystemMemory.ToUInt64()
                        }

                        ' Primaermonitor diesem Adapter zuordnen (Monitor-Handle der Outputs)
                        Dim outIdx As UInteger = 0UI
                        While outIdx < 16UI
                            Dim output As IDXGIOutput = Nothing
                            Dim foundPrimary As Boolean = False
                            Try
                                Dim hrOut As Integer = ad1.EnumOutputs(outIdx, output)
                                If hrOut = DXGI_ERROR_NOT_FOUND OrElse hrOut < 0 OrElse output Is Nothing Then Exit While
                                Dim outDesc As New DXGI_OUTPUT_DESC()
                                If output.GetDesc(outDesc) >= 0 Then
                                    If outDesc.AttachedToDesktop AndAlso primaryMonitor <> IntPtr.Zero AndAlso outDesc.Monitor = primaryMonitor Then
                                        foundPrimary = True
                                    End If
                                End If
                            Finally
                                ReleaseCom(output)
                            End Try
                            If foundPrimary Then entry.IsPrimaryDisplay = True
                            outIdx += 1UI
                        End While

                        ' Live-Budget/Usage je Segment abfragen (read-only)
                        Dim ad3 As IDXGIAdapter3 = TryCast(ad1, IDXGIAdapter3)
                        If ad3 IsNot Nothing Then
                            Dim localInfo As DXGI_QUERY_VIDEO_MEMORY_INFO
                            Dim hrLocal As Integer = ad3.QueryVideoMemoryInfo(0UI, DXGI_MEMORY_SEGMENT_GROUP_LOCAL, localInfo)
                            If hrLocal >= 0 Then
                                entry.HasLocalInfo = True
                                entry.LocalBudgetBytes = localInfo.Budget
                                entry.LocalUsageBytes = localInfo.CurrentUsage
                                entry.LocalReservationBytes = localInfo.CurrentReservation
                                entry.LocalAvailableForReservationBytes = localInfo.AvailableForReservation
                            End If
                            Dim nonLocalInfo As DXGI_QUERY_VIDEO_MEMORY_INFO
                            Dim hrNonLocal As Integer = ad3.QueryVideoMemoryInfo(0UI, DXGI_MEMORY_SEGMENT_GROUP_NON_LOCAL, nonLocalInfo)
                            If hrNonLocal >= 0 Then
                                entry.HasNonLocalInfo = True
                                entry.NonLocalBudgetBytes = nonLocalInfo.Budget
                                entry.NonLocalUsageBytes = nonLocalInfo.CurrentUsage
                                entry.NonLocalReservationBytes = nonLocalInfo.CurrentReservation
                                entry.NonLocalAvailableForReservationBytes = nonLocalInfo.AvailableForReservation
                            End If
                        End If

                        entries.Add(entry)
                        index += 1UI
                    Finally
                        ReleaseCom(ad1)
                    End Try
                End While

                result.Adapters = entries
                result.AdapterCount = entries.Count
                result.HardwareAdapterCount = entries.Where(Function(e) Not e.IsSoftware).Count()
                If entries.Count = 0 Then
                    result.ErrorText = "keine DXGI-Adapter gefunden."
                    Return result
                End If

                Dim pool = entries.Where(Function(e) Not e.IsSoftware).ToList()
                If pool.Count = 0 Then pool = New List(Of DxgiAdapterInfo)(entries)

                Dim selected As DxgiAdapterInfo = Nothing
                Dim reason As String = ""
                Dim preferredMatched As Boolean = False

                If hasPreferredLuid Then
                    For Each e In pool
                        If e.AdapterLuidHighPart = preferredLuidHighPart AndAlso e.AdapterLuidLowPart = preferredLuidLowPart Then
                            selected = e
                            preferredMatched = True
                            reason = "LUID-Vorgabe " & e.LuidText
                            Exit For
                        End If
                    Next
                End If

                If selected Is Nothing AndAlso pool.Count = 1 Then
                    selected = pool(0)
                    reason = If(selected.IsSoftware, "einziger Software-Adapter (Fallback)", "einziger Adapter")
                End If

                If selected Is Nothing Then
                    Dim primaryAdapter = pool.FirstOrDefault(Function(e) e.IsPrimaryDisplay)
                    If primaryAdapter IsNot Nothing Then
                        selected = primaryAdapter
                        reason = "Adapter des Primaermonitors (LUID " & selected.LuidText & ")"
                    End If
                End If

                If selected Is Nothing Then
                    selected = pool.OrderByDescending(Function(e) e.DedicatedVideoMemoryBytes).First()
                    reason = "Multi-GPU-Fallback: groesster dedizierter Speicher"
                End If

                If hasPreferredLuid AndAlso Not preferredMatched Then
                    reason &= " (LUID-Vorgabe nicht gefunden)"
                End If

                selected.IsSelected = True
                selected.SelectionReason = reason
                result.Selected = selected
                result.Success = selected.HasLocalInfo OrElse selected.HasNonLocalInfo
                If Not result.Success Then
                    result.ErrorText = "QueryVideoMemoryInfo lieferte fuer " & selected.AdapterName & " kein Ergebnis (IDXGIAdapter3/Windows 10 oder Treiber nicht unterstuetzt)."
                End If
                Return result
            Catch ex As Exception
                result.Success = False
                result.ErrorText = ex.Message
                Return result
            Finally
                ReleaseCom(factory)
                If rawFactory <> IntPtr.Zero Then
                    Try
                        Marshal.Release(rawFactory)
                    Catch
                    End Try
                End If
            End Try
        End Function

        ''' <summary>
        ''' Liefert einen kompakten, mehrzeiligen Diagnoseblock. Wirft nie eine Exception.
        ''' </summary>
        Public Shared Function BuildDiagnosticsText() As String
            Try
                Return FormatResult(Query())
            Catch ex As Exception
                Return "DXGI Live-VRAM (WDDM, nur lesend): nicht verfuegbar (" & ex.Message & ") - Fallback auf bestehende GPU-Telemetrie."
            End Try
        End Function

        Private Shared Function FormatResult(result As DxgiLiveVramResult) As String
            If result Is Nothing Then Return "DXGI Live-VRAM (WDDM, nur lesend): nicht verfuegbar - Fallback auf bestehende GPU-Telemetrie."
            If Not result.Success OrElse result.Selected Is Nothing Then
                Dim errText = If(String.IsNullOrWhiteSpace(result.ErrorText), "DXGI-Abfrage nicht verfuegbar", result.ErrorText)
                Return "DXGI Live-VRAM (WDDM, nur lesend): nicht verfuegbar (" & errText & ") - Fallback auf bestehende GPU-Telemetrie."
            End If
            Dim inv = CultureInfo.InvariantCulture
            Dim s = result.Selected
            Dim sb As New StringBuilder()
            sb.AppendLine("DXGI Live-VRAM (WDDM, nur lesend, prozessbezogen):")
            sb.AppendLine(String.Format(inv, "  Auswahl: {0} | LUID {1} | {2} | Adapter gesamt {3} (Hardware {4}, Software {5})",
                s.AdapterName, s.LuidText, s.SelectionReason, result.AdapterCount, result.HardwareAdapterCount, result.AdapterCount - result.HardwareAdapterCount))
            sb.AppendLine(String.Format(inv, "  Adapter-Speicher: Dedicated VRAM {0} | Shared System {1}",
                MbText(s.DedicatedVideoMemoryBytes), MbText(s.SharedSystemMemoryBytes)))
            If s.HasLocalInfo Then
                sb.AppendLine(String.Format(inv, "  Lokal (VRAM): Budget {0} | Usage {1} | Reserve {2} | Verfuegbar fuer Reserve {3} | Frei im Budget {4}",
                    MbText(s.LocalBudgetBytes), MbText(s.LocalUsageBytes), MbText(s.LocalReservationBytes),
                    MbText(s.LocalAvailableForReservationBytes), MbText(FreeBudgetBytes(s.LocalBudgetBytes, s.LocalUsageBytes))))
            Else
                sb.AppendLine("  Lokal (VRAM): nicht verfuegbar")
            End If
            If s.HasNonLocalInfo Then
                sb.AppendLine(String.Format(inv, "  NonLocal (Shared): Budget {0} | Usage {1} | Reserve {2} | Verfuegbar fuer Reserve {3} | Frei im Budget {4}",
                    MbText(s.NonLocalBudgetBytes), MbText(s.NonLocalUsageBytes), MbText(s.NonLocalReservationBytes),
                    MbText(s.NonLocalAvailableForReservationBytes), MbText(FreeBudgetBytes(s.NonLocalBudgetBytes, s.NonLocalUsageBytes))))
            Else
                sb.AppendLine("  NonLocal (Shared): nicht verfuegbar")
            End If
            If result.Adapters IsNot Nothing AndAlso result.Adapters.Count > 1 Then
                Dim others = result.Adapters.Where(Function(a) Not Object.ReferenceEquals(a, s)).Select(Function(a) a.AdapterName & " (" & a.LuidText & ", " & MbText(a.DedicatedVideoMemoryBytes) & " dediziert)")
                sb.AppendLine("  Weitere Adapter: " & String.Join("; ", others))
            End If
            sb.Append("  Hinweis: WDDM-Budget/Usage des aufrufenden Prozesses, read-only; keine Reservierung, kein Registry- oder Treibereingriff.")
            Return sb.ToString()
        End Function

        Private Shared Function FreeBudgetBytes(budget As ULong, usage As ULong) As ULong
            If budget > usage Then Return budget - usage
            Return 0UL
        End Function

        Private Shared Function MbText(bytes As ULong) As String
            Return (CDbl(bytes) / 1048576.0).ToString("F1", CultureInfo.InvariantCulture) & " MB"
        End Function

        Private Shared Function FormatLuid(highPart As Integer, lowPart As UInteger) As String
            Return "0x" & highPart.ToString("X8", CultureInfo.InvariantCulture) & ":0x" & lowPart.ToString("X8", CultureInfo.InvariantCulture)
        End Function

        Private Shared Function HrHex(hr As Integer) As String
            Return "0x" & hr.ToString("X8", CultureInfo.InvariantCulture)
        End Function

        Private Shared Sub ReleaseCom(obj As Object)
            If obj Is Nothing Then Return
            Try
                If Marshal.IsComObject(obj) Then Marshal.FinalReleaseComObject(obj)
            Catch
            End Try
        End Sub

    End Class

End Namespace
