Imports System
Imports System.Runtime.InteropServices

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Prozessweite 1-ms-Timerauflösung für optionale Game-Sessions.
    ''' ZeitBeginPeriod/TimeEndPeriod werden strikt paarig über einen Zustandsschalter aufgerufen.
    ''' </summary>
    Public NotInheritable Class TimerResolutionHelper
        Private Const TargetPeriodMs As UInteger = 1UI

        <DllImport("winmm.dll", EntryPoint:="timeBeginPeriod", SetLastError:=True)>
        Private Shared Function TimeBeginPeriod(uPeriod As UInteger) As UInteger
        End Function

        <DllImport("winmm.dll", EntryPoint:="timeEndPeriod", SetLastError:=True)>
        Private Shared Function TimeEndPeriod(uPeriod As UInteger) As UInteger
        End Function

        Private Shared ReadOnly SyncRoot As New Object()
        Private Shared _active As Boolean = False

        Public Shared ReadOnly Property IsActive As Boolean
            Get
                SyncLock SyncRoot
                    Return _active
                End SyncLock
            End Get
        End Property

        Public Shared Function TryActivate(ByRef message As String) As Boolean
            SyncLock SyncRoot
                If _active Then
                    message = "Timer-Auflösung 1 ms bereits aktiv."
                    Return True
                End If
                Try
                    Dim result = TimeBeginPeriod(TargetPeriodMs)
                    If result = 0UI Then
                        _active = True
                        message = "Timer-Auflösung 1 ms aktiv."
                        Return True
                    End If
                    message = String.Format("Timer-Auflösung 1 ms konnte nicht aktiviert werden (Win32-Fehler {0}).", result)
                    Return False
                Catch ex As Exception
                    message = "Timer-Auflösung 1 ms Fehler: " & ex.Message
                    Return False
                End Try
            End SyncLock
        End Function

        Public Shared Function TryDeactivate(ByRef message As String) As Boolean
            SyncLock SyncRoot
                If Not _active Then
                    message = ""
                    Return True
                End If
                Try
                    Dim result = TimeEndPeriod(TargetPeriodMs)
                    If result = 0UI Then
                        _active = False
                        message = "Timer-Auflösung 1 ms beendet."
                        Return True
                    End If
                    message = String.Format("Timer-Auflösung 1 ms konnte nicht beendet werden (Win32-Fehler {0}).", result)
                    Return False
                Catch ex As Exception
                    message = "Timer-Auflösung 1 ms Beenden-Fehler: " & ex.Message
                    Return False
                End Try
            End SyncLock
        End Function

    End Class

End Namespace
