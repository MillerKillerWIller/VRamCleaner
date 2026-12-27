Imports System.Collections.Generic

Namespace VRAMCleanStarLite

    Public Enum ScanMode
        VramOnly = 0
        GameBooster = 1
        BackgroundOnly = 2
        CpuBooster = 3
    End Enum

    Public Class ProcessInfo
        Public Property Pid As Integer
        Public Property Name As String
        Public Property NameKey As String
        Public Property Path As String
        Public Property VRAM_MB As Double
        Public Property WorkingSet_MB As Double
        Public Property CpuPercent As Double
        Public Property Category As String
        Public Property IsVramProcess As Boolean
        Public Property MainWindowTitle As String
        Public Property Reason As String ' For protected processes
        Public Property IsWhitelisted As Boolean
        Public Property IsBlacklisted As Boolean
        Public Property IsGameProcess As Boolean
        Public Property IsUserGame As Boolean
    End Class

    Public Class PriorityRestoreEntry
        Public Property Pid As Integer
        Public Property NameKey As String
        Public Property OriginalPriority As Integer
    End Class

    Public Class AffinityRestoreEntry
        Public Property Pid As Integer
        Public Property NameKey As String
        Public Property OriginalAffinity As Long
    End Class

    Public Class ScanResult
        Public Property ClosableProcesses As New List(Of ProcessInfo)
        Public Property ProtectedProcesses As New List(Of ProcessInfo)
        Public Property TotalClosableVRAM_MB As Double
        Public Property TotalClosableRAM_MB As Double
        Public Property TotalClosableCpuPercent As Double
        Public Property TotalProtectedVRAM_MB As Double
        Public Property TotalProtectedRAM_MB As Double
        Public Property TotalProtectedCpuPercent As Double
        Public Property AdapterNames As New List(Of String)
        Public Property ErrorMessage As String = ""
    End Class

End Namespace
