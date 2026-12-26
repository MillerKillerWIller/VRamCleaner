Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Threading.Tasks
Imports System.Windows.Forms

Namespace VRAMCleanStarLite

    Partial Public Class MainForm
        Inherits Form

        Private _lastScanResult As ScanResult
        Private _maxClosableVram As Double = 0
        Private _maxProtectedVram As Double = 0
        Private ReadOnly _booster As New SystemBooster()
        Private _statusBaseText As String = "Bereit. Klicken Sie SCAN."
        Private _lastCloseSnapshotPath As String = ""
        Private _settings As SettingsStore
        Private _loadingSettings As Boolean = False

        ' Erweiterte Einstellungen
        Private chkAutoGameDetect As CheckBox
        Private chkAutoSession As CheckBox
        Private chkQuickBoostHotkey As CheckBox
        Private chkGameAboveNormal As CheckBox
        Private lblUserGameExes As Label
        Private txtUserGameExe As TextBox
        Private btnBrowseUserGame As Button
        Private btnAddUserGame As Button
        Private btnRemoveUserGame As Button
        Private lstUserGameExes As ListBox
        Private lblSettingsHint As Label
        Private btnLowerPriority As Button

        ' Tray / Hotkey
        Private _notifyIcon As NotifyIcon
        Private _trayMenu As ContextMenuStrip
        Private _miTrayOpen As ToolStripMenuItem
        Private _miTrayQuickBoost As ToolStripMenuItem
        Private _miTrayRestore As ToolStripMenuItem
        Private _miTrayExit As ToolStripMenuItem
        Private _hotkeyRegistered As Boolean = False
        Private Const HotkeyId As Integer = &H5242
        Private Const WmHotkey As Integer = &H312
        Private Const ModAlt As UInteger = 1UI
        Private Const ModControl As UInteger = 2UI
        Private Const ModNoRepeat As UInteger = &H4000UI

        ' Kontextmenü Listen
        Private _processMenu As ContextMenuStrip
        Private _miWhitelistToggle As ToolStripMenuItem
        Private _miBlacklistToggle As ToolStripMenuItem
        Private _contextProcess As ProcessInfo

        ' Auto-Session / Quick-Boost
        Private _gamePollTimer As System.Windows.Forms.Timer
        Private _pollBusy As Boolean = False
        Private _autoSessionOwned As Boolean = False
        Private _noGameSince As Nullable(Of DateTime) = Nothing
        Private _quickBoostBusy As Boolean = False
        Private _scanInProgress As Boolean = False
        Private Const AutoPollIntervalMs As Integer = 5000
        Private Const AutoRestoreGraceSeconds As Double = 10.0

        <DllImport("user32.dll", SetLastError:=True)>
        Private Shared Function RegisterHotKey(hWnd As IntPtr, id As Integer, fsModifiers As UInteger, vk As UInteger) As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Shared Function UnregisterHotKey(hWnd As IntPtr, id As Integer) As Boolean
        End Function

        Private Class DarkMenuColorTable
            Inherits ProfessionalColorTable

            Public Overrides ReadOnly Property MenuItemSelected As Color
                Get
                    Return UiThemeHelper.ColorBorder
                End Get
            End Property

            Public Overrides ReadOnly Property MenuItemBorder As Color
                Get
                    Return UiThemeHelper.ColorBorder
                End Get
            End Property

            Public Overrides ReadOnly Property ToolStripDropDownBackground As Color
                Get
                    Return UiThemeHelper.ColorCard
                End Get
            End Property

            Public Overrides ReadOnly Property ImageMarginGradientBegin As Color
                Get
                    Return UiThemeHelper.ColorCard
                End Get
            End Property

            Public Overrides ReadOnly Property ImageMarginGradientMiddle As Color
                Get
                    Return UiThemeHelper.ColorCard
                End Get
            End Property

            Public Overrides ReadOnly Property ImageMarginGradientEnd As Color
                Get
                    Return UiThemeHelper.ColorCard
                End Get
            End Property
        End Class

        Public Sub New()
            InitializeComponent()
            _settings = SettingsStore.Load()
            SetupUI()
            ApplyModernTheme()
            SetupExtendedUi()
            LoadSettingsToUi()
            WireEvents()
            UpdateSessionUi()
        End Sub

        Private Sub ApplyModernTheme()
            ' Form-Theme
            UiThemeHelper.ApplyTheme(Me)
            Try
                Me.Icon = New Icon("VramClear.ico")
            Catch
            End Try
            Me.Text = "VRAM-CleanStar Lite+"

            ' Top-Panel
            UiThemeHelper.StyleHeaderPanel(panelTop)
            UiThemeHelper.StyleLabelPrimary(lblMode)
            UiThemeHelper.StyleComboBox(cboScanMode)
            UiThemeHelper.StyleLabelSecondary(lblAdapters)
            UiThemeHelper.StyleLabelPrimary(lblMinMB)
            UiThemeHelper.StyleNumericUpDown(numMinMB)
            UiThemeHelper.StyleLabelPrimary(lblMinRamMB)
            UiThemeHelper.StyleNumericUpDown(numMinRamMB)
            UiThemeHelper.StyleLabelPrimary(lblMinCpuPercent)
            UiThemeHelper.StyleNumericUpDown(numMinCpuPercent)
            numMinCpuPercent.DecimalPlaces = 1
            numMinCpuPercent.Increment = 0.5D

            ' SCAN Button
            UiThemeHelper.StyleRoundedButton(btnScan,
                UiThemeHelper.ColorAccentScan,
                UiThemeHelper.ColorAccentScanHover,
                UiThemeHelper.ColorAccentScanPressed)

            ' Game-Session Button
            UiThemeHelper.StyleRoundedButton(btnGameSession,
                UiThemeHelper.ColorAccentScan,
                UiThemeHelper.ColorAccentScanHover,
                UiThemeHelper.ColorAccentScanPressed)

            ' SplitContainer Panels
            UiThemeHelper.StyleCard(splitContainer.Panel1)
            UiThemeHelper.StyleCard(splitContainer.Panel2)
            splitContainer.BackColor = UiThemeHelper.ColorBorder

            ' ListViews
            UiThemeHelper.StyleListView(lvClosable)
            UiThemeHelper.StyleListView(lvProtected)

            ' Section Headers (Labels in TableLayoutPanel)
            StyleSectionHeaderLabel(lblClosableHeader, UiThemeHelper.ColorSectionClosable)
            StyleSectionHeaderLabel(lblProtectedHeader, UiThemeHelper.ColorSectionProtected)

            ' Bottom Panel (TableLayoutPanel)
            tlpBottom.BackColor = UiThemeHelper.ColorBg
            pnlBadges.BackColor = UiThemeHelper.ColorBg
            UiThemeHelper.StyleLabelMuted(lblStatus)

            ' Badge Labels
            StyleBadgeLabel(lblBadgeClosable, UiThemeHelper.ColorAccentScan)
            StyleBadgeLabel(lblBadgeProtected, UiThemeHelper.ColorSectionProtected)

            ' Buttons
            UiThemeHelper.StyleRoundedButton(btnCloseSelected,
                UiThemeHelper.ColorAccentCloseSelected,
                UiThemeHelper.ColorAccentCloseSelectedHover,
                UiThemeHelper.ColorAccentCloseSelectedPressed)

            UiThemeHelper.StyleRoundedButton(btnCloseAll,
                UiThemeHelper.ColorAccentCloseAll,
                UiThemeHelper.ColorAccentCloseAllHover,
                UiThemeHelper.ColorAccentCloseAllPressed)

            ' Draw-Events für ListViews
            AddHandler lvClosable.DrawColumnHeader, AddressOf OnDrawColumnHeader
            AddHandler lvClosable.DrawSubItem, AddressOf OnDrawSubItemClosable
            AddHandler lvProtected.DrawColumnHeader, AddressOf OnDrawColumnHeader
            AddHandler lvProtected.DrawSubItem, AddressOf OnDrawSubItemProtected
        End Sub

        Private Sub StyleSectionHeaderLabel(lbl As Label, indicatorColor As Color)
            lbl.BackColor = UiThemeHelper.ColorCard
            lbl.ForeColor = UiThemeHelper.ColorTextPrimary
            lbl.Font = UiThemeHelper.FontSectionHeader
            lbl.Padding = New Padding(12, 0, 12, 0)
        End Sub

        Private Sub StyleBadgeLabel(lbl As Label, accentColor As Color)
            lbl.BackColor = UiThemeHelper.ColorCard
            lbl.ForeColor = accentColor
            lbl.Font = New Font(UiThemeHelper.FontFamilyName, 8.5F, FontStyle.Bold, GraphicsUnit.Point)
            lbl.Padding = New Padding(8, 0, 8, 0)
            lbl.Margin = New Padding(0, 0, 6, 0)
            lbl.MinimumSize = New Size(150, 32)
            lbl.AutoSize = True
            lbl.TextAlign = ContentAlignment.MiddleLeft
        End Sub

        Private Sub SetupExtendedUi()
            panelTop.Height = 246

            chkAutoGameDetect = New CheckBox With {
                .Name = "chkAutoGameDetect",
                .Text = "Auto-Spielerkennung",
                .Location = New Point(16, 102),
                .AutoSize = True
            }
            chkAutoSession = New CheckBox With {
                .Name = "chkAutoSession",
                .Text = "Auto-Session (Spielstart/Spielende)",
                .Location = New Point(190, 102),
                .AutoSize = True
            }
            chkQuickBoostHotkey = New CheckBox With {
                .Name = "chkQuickBoostHotkey",
                .Text = "Globaler Hotkey Ctrl+Alt+B (Quick Boost)",
                .Location = New Point(442, 102),
                .AutoSize = True
            }
            chkGameAboveNormal = New CheckBox With {
                .Name = "chkGameAboveNormal",
                .Text = "Spiel auf Above Normal (optional)",
                .Location = New Point(742, 102),
                .AutoSize = True
            }

            lblUserGameExes = New Label With {
                .Name = "lblUserGameExes",
                .Text = "Spiel-EXEs:",
                .Location = New Point(16, 141),
                .AutoSize = True
            }
            txtUserGameExe = New TextBox With {
                .Name = "txtUserGameExe",
                .Location = New Point(160, 136),
                .Size = New Size(180, 26)
            }
            btnBrowseUserGame = New Button With {
                .Name = "btnBrowseUserGame",
                .Text = "Datei...",
                .Location = New Point(348, 131),
                .Size = New Size(100, 36)
            }
            btnAddUserGame = New Button With {
                .Name = "btnAddUserGame",
                .Text = "Hinzufügen",
                .Location = New Point(456, 131),
                .Size = New Size(108, 36)
            }
            btnRemoveUserGame = New Button With {
                .Name = "btnRemoveUserGame",
                .Text = "Entfernen",
                .Location = New Point(572, 131),
                .Size = New Size(100, 36)
            }
            lblSettingsHint = New Label With {
                .Name = "lblSettingsHint",
                .Text = "Rechtsklick in den Listen: Whitelist/Blacklist. Priorität senken wirkt auf markierte oder alle erkannten Hintergrundprozesse.",
                .Location = New Point(684, 132),
                .Size = New Size(420, 38)
            }
            btnLowerPriority = New Button With {
                .Name = "btnLowerPriority",
                .Text = "Priorität senken",
                .Location = New Point(864, 174),
                .Size = New Size(240, 36),
                .Enabled = False
            }
            lstUserGameExes = New ListBox With {
                .Name = "lstUserGameExes",
                .Location = New Point(16, 176),
                .Size = New Size(656, 60),
                .SelectionMode = SelectionMode.One,
                .HorizontalScrollbar = True
            }

            panelTop.Controls.Add(chkAutoGameDetect)
            panelTop.Controls.Add(chkAutoSession)
            panelTop.Controls.Add(chkQuickBoostHotkey)
            panelTop.Controls.Add(chkGameAboveNormal)
            panelTop.Controls.Add(lblUserGameExes)
            panelTop.Controls.Add(txtUserGameExe)
            panelTop.Controls.Add(btnBrowseUserGame)
            panelTop.Controls.Add(btnAddUserGame)
            panelTop.Controls.Add(btnRemoveUserGame)
            panelTop.Controls.Add(lblSettingsHint)
            panelTop.Controls.Add(lstUserGameExes)
            panelTop.Controls.Add(btnLowerPriority)

            ' Erweiterte Optik
            UiThemeHelper.StyleCheckBox(chkAutoGameDetect)
            UiThemeHelper.StyleCheckBox(chkAutoSession)
            UiThemeHelper.StyleCheckBox(chkQuickBoostHotkey)
            UiThemeHelper.StyleCheckBox(chkGameAboveNormal)
            UiThemeHelper.StyleLabelPrimary(lblUserGameExes)
            UiThemeHelper.StyleTextBox(txtUserGameExe)
            UiThemeHelper.StyleListBox(lstUserGameExes)
            UiThemeHelper.StyleLabelMuted(lblSettingsHint)

            UiThemeHelper.StyleRoundedButton(btnBrowseUserGame,
                UiThemeHelper.ColorAccentScan,
                UiThemeHelper.ColorAccentScanHover,
                UiThemeHelper.ColorAccentScanPressed)
            UiThemeHelper.StyleRoundedButton(btnAddUserGame,
                UiThemeHelper.ColorAccentScan,
                UiThemeHelper.ColorAccentScanHover,
                UiThemeHelper.ColorAccentScanPressed)
            UiThemeHelper.StyleRoundedButton(btnRemoveUserGame,
                UiThemeHelper.ColorAccentCloseAll,
                UiThemeHelper.ColorAccentCloseAllHover,
                UiThemeHelper.ColorAccentCloseAllPressed)
            UiThemeHelper.StyleRoundedButton(btnLowerPriority,
                UiThemeHelper.ColorSectionProtected,
                Color.FromArgb(217, 119, 6),
                Color.FromArgb(180, 83, 9))

            btnBrowseUserGame.Size = New Size(100, 36)
            btnAddUserGame.Size = New Size(108, 36)
            btnRemoveUserGame.Size = New Size(100, 36)
            btnLowerPriority.Size = New Size(240, 36)
            Dim smallButtonFont As New Font(UiThemeHelper.FontFamilyName, 8.5F, FontStyle.Bold, GraphicsUnit.Point)
            btnBrowseUserGame.Font = smallButtonFont
            btnAddUserGame.Font = smallButtonFont
            btnRemoveUserGame.Font = smallButtonFont

            SetupTrayIcon()
            SetupProcessContextMenu()

            _gamePollTimer = New System.Windows.Forms.Timer With {
                .Interval = AutoPollIntervalMs
            }
            AddHandler _gamePollTimer.Tick, AddressOf GamePollTimer_Tick
            components.Add(_gamePollTimer)
        End Sub

        Private Sub SetupTrayIcon()
            Dim darkMenuRenderer As New ToolStripProfessionalRenderer(New DarkMenuColorTable())
            _trayMenu = New ContextMenuStrip With {
                .Renderer = darkMenuRenderer,
                .BackColor = UiThemeHelper.ColorCard,
                .ForeColor = UiThemeHelper.ColorTextPrimary
            }
            _miTrayOpen = New ToolStripMenuItem("Öffnen") With {.ForeColor = UiThemeHelper.ColorTextPrimary}
            _miTrayQuickBoost = New ToolStripMenuItem("Quick Boost (Scan + Session)") With {.ForeColor = UiThemeHelper.ColorTextPrimary}
            _miTrayRestore = New ToolStripMenuItem("Session Restore") With {.ForeColor = UiThemeHelper.ColorTextPrimary}
            _miTrayExit = New ToolStripMenuItem("Beenden") With {.ForeColor = UiThemeHelper.ColorTextPrimary}
            _trayMenu.Items.AddRange(New ToolStripItem() {
                _miTrayOpen,
                _miTrayQuickBoost,
                _miTrayRestore,
                New ToolStripSeparator(),
                _miTrayExit
            })
            AddHandler _miTrayOpen.Click, AddressOf TrayOpen_Click
            AddHandler _miTrayQuickBoost.Click, AddressOf TrayQuickBoost_Click
            AddHandler _miTrayRestore.Click, AddressOf TrayRestore_Click
            AddHandler _miTrayExit.Click, AddressOf TrayExit_Click

            Dim trayIcon As Icon = If(Me.Icon, SystemIcons.Application)
            _notifyIcon = New NotifyIcon With {
                .Icon = trayIcon,
                .Text = "VRAM-CleanStar Lite+",
                .ContextMenuStrip = _trayMenu,
                .Visible = True
            }
            AddHandler _notifyIcon.DoubleClick, AddressOf TrayOpen_Click
            components.Add(_notifyIcon)
            components.Add(_trayMenu)
        End Sub

        Private Sub SetupProcessContextMenu()
            Dim darkMenuRenderer As New ToolStripProfessionalRenderer(New DarkMenuColorTable())
            _processMenu = New ContextMenuStrip With {
                .Renderer = darkMenuRenderer,
                .BackColor = UiThemeHelper.ColorCard,
                .ForeColor = UiThemeHelper.ColorTextPrimary
            }
            _miWhitelistToggle = New ToolStripMenuItem("Zur Whitelist hinzufügen") With {.ForeColor = UiThemeHelper.ColorTextPrimary}
            _miBlacklistToggle = New ToolStripMenuItem("Zur Blacklist hinzufügen") With {.ForeColor = UiThemeHelper.ColorTextPrimary}
            _processMenu.Items.AddRange(New ToolStripItem() {_miWhitelistToggle, _miBlacklistToggle})
            AddHandler _miWhitelistToggle.Click, AddressOf WhitelistToggle_Click
            AddHandler _miBlacklistToggle.Click, AddressOf BlacklistToggle_Click
            AddHandler _processMenu.Opening, AddressOf ProcessMenu_Opening

            lvClosable.ContextMenuStrip = _processMenu
            lvProtected.ContextMenuStrip = _processMenu
            AddHandler lvClosable.MouseDown, AddressOf lvProcess_MouseDown
            AddHandler lvProtected.MouseDown, AddressOf lvProcess_MouseDown
            components.Add(_processMenu)
        End Sub

        Private Sub WireEvents()
            AddHandler btnScan.Click, AddressOf btnScan_Click
            AddHandler btnGameSession.Click, AddressOf btnGameSession_Click
            AddHandler Me.Shown, AddressOf MainForm_Shown
            AddHandler Me.FormClosing, AddressOf MainForm_FormClosing
            AddHandler lvClosable.ItemChecked, AddressOf lvClosable_ItemChecked
            AddHandler btnCloseSelected.Click, AddressOf btnCloseSelected_Click
            AddHandler btnCloseAll.Click, AddressOf btnCloseAll_Click

            AddHandler numMinMB.ValueChanged, AddressOf SettingsControl_Changed
            AddHandler numMinRamMB.ValueChanged, AddressOf SettingsControl_Changed
            AddHandler numMinCpuPercent.ValueChanged, AddressOf SettingsControl_Changed
            AddHandler cboScanMode.SelectedIndexChanged, AddressOf SettingsControl_Changed
            AddHandler chkAutoGameDetect.CheckedChanged, AddressOf chkAutoGameDetect_CheckedChanged
            AddHandler chkAutoSession.CheckedChanged, AddressOf chkAutoSession_CheckedChanged
            AddHandler chkQuickBoostHotkey.CheckedChanged, AddressOf chkQuickBoostHotkey_CheckedChanged
            AddHandler chkGameAboveNormal.CheckedChanged, AddressOf SettingsControl_Changed

            AddHandler txtUserGameExe.KeyDown, AddressOf txtUserGameExe_KeyDown
            AddHandler btnBrowseUserGame.Click, AddressOf btnBrowseUserGame_Click
            AddHandler btnAddUserGame.Click, AddressOf btnAddUserGame_Click
            AddHandler btnRemoveUserGame.Click, AddressOf btnRemoveUserGame_Click
            AddHandler btnLowerPriority.Click, AddressOf btnLowerPriority_Click
        End Sub

        Private Sub SetupUI()
            ' Double buffering für ListViews (via Reflection da Protected)
            GetType(ListView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic Or BindingFlags.Instance Or BindingFlags.SetProperty,
                Nothing, lvClosable, New Object() {True})
            GetType(ListView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic Or BindingFlags.Instance Or BindingFlags.SetProperty,
                Nothing, lvProtected, New Object() {True})

            ' Standardmodus: Game Booster
            cboScanMode.SelectedIndex = 1
            cboScanMode.DropDownWidth = 300

            ' Spaltenbreiten initial setzen
            ConfigureColumns()
        End Sub

        Private Sub ConfigureColumns()
            ' lvClosable: PID, Name, VRAM, RAM, CPU, Typ/Kategorie, Window
            chClosablePid.Width = 44
            chClosableName.Width = 180
            chClosableVRAM.Width = 90
            chClosableVRAM.TextAlign = HorizontalAlignment.Right
            chClosableRAM.Width = 90
            chClosableRAM.TextAlign = HorizontalAlignment.Right
            chClosableCpu.Width = 75
            chClosableCpu.TextAlign = HorizontalAlignment.Right
            chClosableCategory.Width = 105
            chClosableCategory.TextAlign = HorizontalAlignment.Left
            chClosableWindow.Width = -2 ' Fill

            ' lvProtected: PID, Name, VRAM, RAM, CPU, Typ/Kategorie, Grund, Window
            chProtectedPid.Width = 60
            chProtectedName.Width = 175
            chProtectedVRAM.Width = 85
            chProtectedVRAM.TextAlign = HorizontalAlignment.Right
            chProtectedRAM.Width = 85
            chProtectedRAM.TextAlign = HorizontalAlignment.Right
            chProtectedCpu.Width = 70
            chProtectedCpu.TextAlign = HorizontalAlignment.Right
            chProtectedCategory.Width = 100
            chProtectedCategory.TextAlign = HorizontalAlignment.Left
            chProtectedReason.Width = 160
            chProtectedWindow.Width = -2 ' Fill
        End Sub

        Private Function GetSelectedScanMode() As ScanMode
            Select Case cboScanMode.SelectedIndex
                Case 0
                    Return ScanMode.VramOnly
                Case 1
                    Return ScanMode.CpuBooster
                Case 2
                    Return ScanMode.BackgroundOnly
                Case Else
                    Return ScanMode.CpuBooster
            End Select
        End Function

        Private Shared Function ModeToIndex(mode As ScanMode) As Integer
            Select Case mode
                Case ScanMode.VramOnly
                    Return 0
                Case ScanMode.BackgroundOnly
                    Return 2
                Case Else
                    Return 1
            End Select
        End Function

        Private Shared Function ClampNumeric(value As Double, min As Decimal, max As Decimal) As Decimal
            Dim v = CDec(value)
            If v < min Then v = min
            If v > max Then v = max
            Return v
        End Function

        Private Sub LoadSettingsToUi()
            _loadingSettings = True
            Try
                numMinMB.Value = ClampNumeric(_settings.MinVramMB, numMinMB.Minimum, numMinMB.Maximum)
                numMinRamMB.Value = ClampNumeric(_settings.MinRamMB, numMinRamMB.Minimum, numMinRamMB.Maximum)
                numMinCpuPercent.Value = ClampNumeric(_settings.MinCpuPercent, numMinCpuPercent.Minimum, numMinCpuPercent.Maximum)
                cboScanMode.SelectedIndex = ModeToIndex(_settings.LastScanMode)
                chkAutoGameDetect.Checked = _settings.AutoGameDetectEnabled
                chkAutoSession.Checked = _settings.AutoSessionEnabled
                chkQuickBoostHotkey.Checked = _settings.QuickBoostHotkeyEnabled
                chkGameAboveNormal.Checked = _settings.GameAboveNormalEnabled
                RefreshUserGameList()
            Finally
                _loadingSettings = False
            End Try
        End Sub

        Private Sub SyncSettingsFromUi()
            If _settings Is Nothing Then Return
            _settings.MinVramMB = CDbl(numMinMB.Value)
            _settings.MinRamMB = CDbl(numMinRamMB.Value)
            _settings.MinCpuPercent = CDbl(numMinCpuPercent.Value)
            _settings.LastScanMode = GetSelectedScanMode()
            _settings.AutoGameDetectEnabled = chkAutoGameDetect.Checked
            _settings.AutoSessionEnabled = chkAutoSession.Checked
            _settings.QuickBoostHotkeyEnabled = chkQuickBoostHotkey.Checked
            _settings.GameAboveNormalEnabled = chkGameAboveNormal.Checked
        End Sub

        Private Sub SaveSettingsFromUi()
            If _loadingSettings OrElse _settings Is Nothing Then Return
            SyncSettingsFromUi()
            If Not _settings.Save() Then
                SetStatus("Warnung: settings.json konnte nicht gespeichert werden.")
            End If
        End Sub

        Private Sub SettingsControl_Changed(sender As Object, e As EventArgs)
            If _loadingSettings Then Return
            SaveSettingsFromUi()
        End Sub

        Private Sub chkAutoGameDetect_CheckedChanged(sender As Object, e As EventArgs)
            If _loadingSettings Then Return
            SaveSettingsFromUi()
            RescanAfterSettingsChange()
        End Sub

        Private Async Sub chkAutoSession_CheckedChanged(sender As Object, e As EventArgs)
            If _loadingSettings Then Return
            SaveSettingsFromUi()
            _gamePollTimer.Enabled = chkAutoSession.Checked AndAlso Me.Visible
            _noGameSince = Nothing
            If Not chkAutoSession.Checked AndAlso _autoSessionOwned AndAlso _booster.IsSessionActive Then
                Try
                    Dim result = Await Task.Run(Function() _booster.RestoreSession())
                    _autoSessionOwned = False
                    UpdateSessionUi()
                    SetStatus(If(result.Success, "Auto-Session beendet: " & result.Message, "Auto-Session Restore fehlgeschlagen: " & result.Message))
                Catch ex As Exception
                    SetStatus("Auto-Session Restore Fehler: " & ex.Message)
                End Try
            End If
        End Sub

        Private Sub chkQuickBoostHotkey_CheckedChanged(sender As Object, e As EventArgs)
            If _loadingSettings Then Return
            SaveSettingsFromUi()
            If chkQuickBoostHotkey.Checked Then
                RegisterQuickBoostHotkey()
            Else
                UnregisterQuickBoostHotkey()
                SetStatus("Hotkey Ctrl+Alt+B deaktiviert.")
            End If
        End Sub

        Private Sub RefreshUserGameList()
            lstUserGameExes.BeginUpdate()
            Try
                lstUserGameExes.Items.Clear()
                For Each item As String In _settings.UserGameExes
                    lstUserGameExes.Items.Add(item)
                Next
            Finally
                lstUserGameExes.EndUpdate()
            End Try
        End Sub

        Private Function AddUserGameFromText(raw As String) As Boolean
            Dim key = SettingsStore.NormalizeProcessName(raw)
            If String.IsNullOrEmpty(key) Then
                SetStatus("Ungültiger Prozessname/Dateiname.")
                Return False
            End If
            If Not SettingsStore.AddNormalized(_settings.UserGameExes, key) Then
                SetStatus("Spiel-EXE bereits vorhanden: " & key)
                Return False
            End If
            RefreshUserGameList()
            SaveSettingsFromUi()
            SetStatus("Spiel-EXE hinzugefügt: " & key)
            RescanAfterSettingsChange()
            Return True
        End Function

        Private Sub txtUserGameExe_KeyDown(sender As Object, e As KeyEventArgs)
            If e.KeyCode = Keys.Enter Then
                e.SuppressKeyPress = True
                If AddUserGameFromText(txtUserGameExe.Text) Then txtUserGameExe.Clear()
            End If
        End Sub

        Private Sub btnAddUserGame_Click(sender As Object, e As EventArgs)
            If AddUserGameFromText(txtUserGameExe.Text) Then
                txtUserGameExe.Clear()
            End If
        End Sub

        Private Sub btnBrowseUserGame_Click(sender As Object, e As EventArgs)
            Using dlg As New OpenFileDialog()
                dlg.Title = "Spiel-EXE auswählen"
                dlg.Filter = "Programme (*.exe)|*.exe|Alle Dateien (*.*)|*.*"
                dlg.Multiselect = False
                dlg.CheckFileExists = True
                If dlg.ShowDialog(Me) = DialogResult.OK Then
                    AddUserGameFromText(Path.GetFileName(dlg.FileName))
                End If
            End Using
        End Sub

        Private Sub btnRemoveUserGame_Click(sender As Object, e As EventArgs)
            Dim selected = TryCast(lstUserGameExes.SelectedItem, String)
            If String.IsNullOrEmpty(selected) Then
                SetStatus("Bitte zuerst eine Spiel-EXE in der Liste markieren.")
                Return
            End If
            If SettingsStore.RemoveNormalized(_settings.UserGameExes, selected) Then
                RefreshUserGameList()
                SaveSettingsFromUi()
                SetStatus("Spiel-EXE entfernt: " & selected)
                RescanAfterSettingsChange()
            End If
        End Sub

        Private Sub RescanAfterSettingsChange()
            If btnScan.Enabled AndAlso Not _scanInProgress AndAlso Not _quickBoostBusy AndAlso _lastScanResult IsNot Nothing Then
                btnScan.PerformClick()
            End If
        End Sub

        Private Sub lvProcess_MouseDown(sender As Object, e As MouseEventArgs)
            If e.Button <> MouseButtons.Right Then Return
            Dim lv = TryCast(sender, ListView)
            If lv Is Nothing Then
                _contextProcess = Nothing
                Return
            End If
            Dim hit = lv.HitTest(e.Location)
            If hit.Item Is Nothing Then
                _contextProcess = Nothing
            Else
                _contextProcess = TryCast(hit.Item.Tag, ProcessInfo)
            End If
        End Sub

        Private Sub ProcessMenu_Opening(sender As Object, e As System.ComponentModel.CancelEventArgs)
            If _contextProcess Is Nothing Then
                _miWhitelistToggle.Enabled = False
                _miBlacklistToggle.Enabled = False
                _miWhitelistToggle.Text = "Zur Whitelist hinzufügen"
                _miBlacklistToggle.Text = "Zur Blacklist hinzufügen"
                Return
            End If
            Dim p = _contextProcess
            Dim isWhitelisted = _settings.IsWhitelisted(p.NameKey)
            Dim isBlacklisted = _settings.IsBlacklisted(p.NameKey)
            _miWhitelistToggle.Enabled = True
            _miWhitelistToggle.Text = If(isWhitelisted, "Von Whitelist entfernen", "Zur Whitelist hinzufügen")
            _miBlacklistToggle.Enabled = (p.Reason <> "Eigener Prozess")
            _miBlacklistToggle.Text = If(isBlacklisted, "Von Blacklist entfernen", "Zur Blacklist hinzufügen")
        End Sub

        Private Sub WhitelistToggle_Click(sender As Object, e As EventArgs)
            Dim p = _contextProcess
            If p Is Nothing Then Return
            Dim key = SettingsStore.NormalizeProcessName(p.NameKey)
            If String.IsNullOrEmpty(key) Then Return
            If _settings.IsWhitelisted(key) Then
                SettingsStore.RemoveNormalized(_settings.UserWhitelist, key)
                SetStatus("Von Whitelist entfernt: " & key)
            Else
                SettingsStore.AddNormalized(_settings.UserWhitelist, key)
                SettingsStore.RemoveNormalized(_settings.UserBlacklist, key)
                SetStatus("Zur Whitelist hinzugefügt: " & key)
            End If
            SaveSettingsFromUi()
            RescanAfterSettingsChange()
        End Sub

        Private Sub BlacklistToggle_Click(sender As Object, e As EventArgs)
            Dim p = _contextProcess
            If p Is Nothing Then Return
            Dim key = SettingsStore.NormalizeProcessName(p.NameKey)
            If String.IsNullOrEmpty(key) Then Return
            If _settings.IsBlacklisted(key) Then
                SettingsStore.RemoveNormalized(_settings.UserBlacklist, key)
                SetStatus("Von Blacklist entfernt: " & key)
            Else
                SettingsStore.AddNormalized(_settings.UserBlacklist, key)
                SettingsStore.RemoveNormalized(_settings.UserWhitelist, key)
                SetStatus("Zur Blacklist hinzugefügt: " & key)
            End If
            SaveSettingsFromUi()
            RescanAfterSettingsChange()
        End Sub

        Private Sub RegisterQuickBoostHotkey()
            If _hotkeyRegistered Then Return
            Try
                If Not Me.IsHandleCreated Then Return
                If RegisterHotKey(Me.Handle, HotkeyId, ModControl Or ModAlt Or ModNoRepeat, CUInt(Keys.B)) Then
                    _hotkeyRegistered = True
                Else
                    _hotkeyRegistered = False
                    SetStatus("Hotkey Ctrl+Alt+B konnte nicht registriert werden (evtl. bereits belegt).")
                End If
            Catch ex As Exception
                _hotkeyRegistered = False
                SetStatus("Hotkey Fehler: " & ex.Message)
            End Try
        End Sub

        Private Sub UnregisterQuickBoostHotkey()
            If Not _hotkeyRegistered Then Return
            Try
                If Me.IsHandleCreated Then UnregisterHotKey(Me.Handle, HotkeyId)
            Catch
            End Try
            _hotkeyRegistered = False
        End Sub

        Protected Overrides Sub WndProc(ByRef m As Message)
            MyBase.WndProc(m)
            If m.Msg = WmHotkey AndAlso m.WParam.ToInt64() = HotkeyId Then
                RunQuickBoost()
            End If
        End Sub

        Protected Overrides Sub OnFormClosed(e As FormClosedEventArgs)
            Try
                If _gamePollTimer IsNot Nothing Then _gamePollTimer.Stop()
            Catch
            End Try
            UnregisterQuickBoostHotkey()
            Try
                If _notifyIcon IsNot Nothing Then _notifyIcon.Visible = False
            Catch
            End Try
            MyBase.OnFormClosed(e)
        End Sub

        Private Sub SetInputsEnabled(enabled As Boolean)
            btnScan.Enabled = enabled
            btnGameSession.Enabled = enabled
            cboScanMode.Enabled = enabled
            numMinMB.Enabled = enabled
            numMinRamMB.Enabled = enabled
            numMinCpuPercent.Enabled = enabled
            btnLowerPriority.Enabled = enabled
            btnAddUserGame.Enabled = enabled
            btnRemoveUserGame.Enabled = enabled
            btnBrowseUserGame.Enabled = enabled
            txtUserGameExe.Enabled = enabled
            lstUserGameExes.Enabled = enabled
        End Sub

        Private Sub SetStatus(coreText As String)
            _statusBaseText = coreText
            RefreshStatusText()
        End Sub

        Private Sub RefreshStatusText()
            Dim sessionText = _booster.GetSessionSummaryText()
            Dim quick = _booster.GetSystemQuickStatus()
            Dim powerInfo = If(quick.OnAcPower.HasValue, If(quick.OnAcPower.Value, " | Netzbetrieb", " | Akkubetrieb"), "")
            lblStatus.Text = sessionText & " | " & quick.ToShortString() & powerInfo & " | " & _statusBaseText
        End Sub

        Private Sub UpdateSessionUi()
            Dim isActive = _booster.IsSessionActive
            Dim pending = _booster.HasPendingSessionFile()
            If isActive Then
                btnGameSession.Text = "Game-Session: Restore"
                UiThemeHelper.UpdateRoundedButtonStyle(btnGameSession,
                    UiThemeHelper.ColorAccentCloseSelected,
                    UiThemeHelper.ColorAccentCloseSelectedHover,
                    UiThemeHelper.ColorAccentCloseSelectedPressed)
            ElseIf pending Then
                btnGameSession.Text = "Game-Session: Restore"
                UiThemeHelper.UpdateRoundedButtonStyle(btnGameSession,
                    UiThemeHelper.ColorSectionProtected,
                    Color.FromArgb(217, 119, 6),
                    Color.FromArgb(180, 83, 9))
            Else
                btnGameSession.Text = "Game-Session: Start"
                UiThemeHelper.UpdateRoundedButtonStyle(btnGameSession,
                    UiThemeHelper.ColorAccentScan,
                    UiThemeHelper.ColorAccentScanHover,
                    UiThemeHelper.ColorAccentScanPressed)
            End If
            RefreshStatusText()
        End Sub

        Private Async Sub btnScan_Click(sender As Object, e As EventArgs)
            Await RunScanCoreAsync(False)
        End Sub

        Private Async Function RunScanCoreAsync(keepInputsDisabled As Boolean) As Task(Of Boolean)
            If _scanInProgress Then Return False
            _scanInProgress = True
            Dim ok As Boolean = False
            Dim mode = GetSelectedScanMode()
            Dim minMB = CDbl(numMinMB.Value)
            Dim minRamMB = CDbl(numMinRamMB.Value)
            Dim minCpuPercent = CDbl(numMinCpuPercent.Value)
            SyncSettingsFromUi()

            Try
                SetInputsEnabled(False)
                btnCloseSelected.Enabled = False
                btnCloseAll.Enabled = False
                btnScan.Text = "SCAN..."
                SetStatus("Scanne Prozesse (" & cboScanMode.Text & ")...")
                lvClosable.Items.Clear()
                lvProtected.Items.Clear()
                _lastScanResult = Nothing
                lblBadgeClosable.Text = "Schließbar: 0 MB VRAM / 0 MB RAM / 0.0% CPU (0)"
                lblBadgeProtected.Text = "Geschützt: 0 MB VRAM / 0 MB RAM / 0.0% CPU (0)"
                lblAdapters.Text = "GPU-Adapter: -"
                UpdateSectionHeaders()

                Dim scanSettings = _settings
                _lastScanResult = Await Task.Run(Function() ProcessScanner.Scan(minMB, mode, minRamMB, minCpuPercent, scanSettings))

                If _lastScanResult Is Nothing Then
                    SetStatus("Fehler: Scan lieferte kein Ergebnis.")
                ElseIf Not String.IsNullOrEmpty(_lastScanResult.ErrorMessage) Then
                    SetStatus("Fehler: " & _lastScanResult.ErrorMessage)
                Else
                    PopulateLists()
                    lblAdapters.Text = String.Format("GPU-Adapter: {0}  |  Modus: {1}  |  Schwellen: VRAM >= {2:F0} MB, CPU >= {3:F1} %, RAM >= {4:F0} MB",
                        String.Join(", ", _lastScanResult.AdapterNames), cboScanMode.Text, minMB, minCpuPercent, minRamMB)
                    SetStatus(String.Format("Fertig: {0} schließbar ({1:F1} MB VRAM / {2:F1} MB RAM / {3:F1}% CPU), {4} geschützt.",
                        _lastScanResult.ClosableProcesses.Count, _lastScanResult.TotalClosableVRAM_MB,
                        _lastScanResult.TotalClosableRAM_MB, _lastScanResult.TotalClosableCpuPercent, _lastScanResult.ProtectedProcesses.Count))
                    ok = True
                End If
            Catch ex As Exception
                SetStatus("Fehler: " & ex.Message)
            Finally
                _scanInProgress = False
                If Not keepInputsDisabled Then
                    SetInputsEnabled(True)
                    btnScan.Text = "SCAN"
                    UpdateButtonStates()
                End If
            End Try
            Return ok
        End Function

        Private Async Sub RunQuickBoost()
            If _quickBoostBusy OrElse _scanInProgress OrElse Not btnScan.Enabled Then Return
            _quickBoostBusy = True
            Try
                Dim scanOk = Await RunScanCoreAsync(True)
                If Not scanOk OrElse _lastScanResult Is Nothing Then Return

                SetStatus("Quick Boost: Starte Session und senke Prioritäten...")
                Dim sessionMsg As String = ""
                If Not _booster.IsSessionActive AndAlso Not _booster.HasPendingActiveSessionFile() Then
                    Dim startResult = Await Task.Run(Function() _booster.StartSession())
                    If startResult.Success Then
                        sessionMsg = "Session: " & startResult.Message
                        If _settings.GameAboveNormalEnabled AndAlso _booster.IsSessionActive Then
                            Dim gameSettings = _settings
                            Dim gameRes = Await Task.Run(Function() _booster.RaiseGamePriorities(gameSettings))
                            If gameRes.Changed > 0 Then sessionMsg &= " | Spiel-Priorität angehoben: " & gameRes.Changed
                        End If
                    Else
                        sessionMsg = "Session: " & startResult.Message
                    End If
                ElseIf _booster.IsSessionActive Then
                    sessionMsg = "Session bereits aktiv."
                Else
                    sessionMsg = "Session: offene Session aus früherem Lauf vorhanden (bitte Session Restore)."
                End If

                Dim candidates As New List(Of ProcessInfo)()
                candidates.AddRange(_lastScanResult.ClosableProcesses)
                Dim prioSettings = _settings
                Dim prio = Await Task.Run(Function() _booster.LowerPriorities(candidates, prioSettings))

                UpdateSessionUi()
                SetStatus("Quick Boost: " & prio.Message & " | " & sessionMsg)
            Catch ex As Exception
                SetStatus("Quick Boost Fehler: " & ex.Message)
            Finally
                _quickBoostBusy = False
                btnScan.Text = "SCAN"
                SetInputsEnabled(True)
                UpdateSessionUi()
                UpdateButtonStates()
            End Try
        End Sub

        Private Sub PopulateLists()
            lvClosable.BeginUpdate()
            lvProtected.BeginUpdate()

            ' Max VRAM für ProgressBars berechnen
            _maxClosableVram = If(_lastScanResult.ClosableProcesses.Count > 0,
                _lastScanResult.ClosableProcesses.Max(Function(p) p.VRAM_MB), 0)
            _maxProtectedVram = If(_lastScanResult.ProtectedProcesses.Count > 0,
                _lastScanResult.ProtectedProcesses.Max(Function(p) p.VRAM_MB), 0)

            UiThemeHelper.SetMaxVramCache("closable", _maxClosableVram)
            UiThemeHelper.SetMaxVramCache("protected", _maxProtectedVram)

            For Each p As ProcessInfo In _lastScanResult.ClosableProcesses
                Dim item As New ListViewItem(p.Pid.ToString())
                item.SubItems.Add(p.NameKey)
                item.SubItems.Add(p.VRAM_MB.ToString("F1"))
                item.SubItems.Add(p.WorkingSet_MB.ToString("F1"))
                item.SubItems.Add(p.CpuPercent.ToString("F1"))
                item.SubItems.Add(If(String.IsNullOrEmpty(p.Category), "", p.Category))
                item.SubItems.Add(If(String.IsNullOrEmpty(p.MainWindowTitle), "", p.MainWindowTitle))
                item.Tag = p
                lvClosable.Items.Add(item)
            Next

            For Each p As ProcessInfo In _lastScanResult.ProtectedProcesses
                Dim item As New ListViewItem(p.Pid.ToString())
                item.SubItems.Add(p.NameKey)
                item.SubItems.Add(p.VRAM_MB.ToString("F1"))
                item.SubItems.Add(p.WorkingSet_MB.ToString("F1"))
                item.SubItems.Add(p.CpuPercent.ToString("F1"))
                item.SubItems.Add(If(String.IsNullOrEmpty(p.Category), "", p.Category))
                item.SubItems.Add(If(String.IsNullOrEmpty(p.Reason), "", p.Reason))
                item.SubItems.Add(If(String.IsNullOrEmpty(p.MainWindowTitle), "", p.MainWindowTitle))
                item.Tag = p
                lvProtected.Items.Add(item)
            Next

            lvClosable.EndUpdate()
            lvProtected.EndUpdate()

            ' Spaltenbreiten anpassen
            AutoSizeColumns()

            ' Section Header Counts aktualisieren
            UpdateSectionHeaders()

            lblBadgeClosable.Text = String.Format("Schließbar: {0:F0} MB VRAM / {1:F0} MB RAM / {2:F1}% CPU ({3})",
                _lastScanResult.TotalClosableVRAM_MB, _lastScanResult.TotalClosableRAM_MB, _lastScanResult.TotalClosableCpuPercent, _lastScanResult.ClosableProcesses.Count)
            lblBadgeProtected.Text = String.Format("Geschützt: {0:F0} MB VRAM / {1:F0} MB RAM / {2:F1}% CPU ({3})",
                _lastScanResult.TotalProtectedVRAM_MB, _lastScanResult.TotalProtectedRAM_MB, _lastScanResult.TotalProtectedCpuPercent, _lastScanResult.ProtectedProcesses.Count)
        End Sub

        Private Sub AutoSizeColumns()
            ' lvClosable: PID, Name, VRAM, RAM, CPU, Typ/Kategorie, Window
            lvClosable.AutoResizeColumns(ColumnHeaderAutoResizeStyle.HeaderSize)
            chClosablePid.Width = 44 ' Fixed for checkbox
            chClosableName.Width = 180
            chClosableVRAM.Width = 90
            chClosableRAM.Width = 90
            chClosableCpu.Width = 75
            chClosableCategory.Width = 105
            chClosableWindow.Width = -2 ' Fill remaining space

            ' lvProtected: PID, Name, VRAM, RAM, CPU, Typ/Kategorie, Grund, Window
            lvProtected.AutoResizeColumns(ColumnHeaderAutoResizeStyle.HeaderSize)
            chProtectedPid.Width = 60
            chProtectedName.Width = 175
            chProtectedVRAM.Width = 85
            chProtectedRAM.Width = 85
            chProtectedCpu.Width = 70
            chProtectedCategory.Width = 100
            chProtectedReason.Width = 160
            chProtectedWindow.Width = -2 ' Fill remaining space
        End Sub

        Private Sub UpdateSectionHeaders()
            Dim closableCount = If(_lastScanResult IsNot Nothing AndAlso _lastScanResult.ClosableProcesses IsNot Nothing, _lastScanResult.ClosableProcesses.Count, 0)
            Dim protectedCount = If(_lastScanResult IsNot Nothing AndAlso _lastScanResult.ProtectedProcesses IsNot Nothing, _lastScanResult.ProtectedProcesses.Count, 0)

            lblClosableHeader.Text = String.Format("SCHLIEßBARE PROZESSE  ({0})", closableCount)
            lblProtectedHeader.Text = String.Format("GESCHÜTZTE PROZESSE  ({0})", protectedCount)
        End Sub

        Private Sub UpdateButtonStates()
            Dim hasChecked = lvClosable.CheckedItems.Count > 0
            Dim hasClosable = _lastScanResult IsNot Nothing AndAlso _lastScanResult.ClosableProcesses.Count > 0

            btnCloseSelected.Enabled = hasChecked
            btnCloseAll.Enabled = hasClosable
            btnLowerPriority.Enabled = btnScan.Enabled AndAlso (hasChecked OrElse hasClosable)
        End Sub

        Private Sub lvClosable_ItemChecked(sender As Object, e As ItemCheckedEventArgs)
            UpdateButtonStates()
            ' Row repaint für Checkbox-Änderung
            lvClosable.Invalidate(e.Item.Bounds)
        End Sub

        Private Async Sub btnLowerPriority_Click(sender As Object, e As EventArgs)
            Dim candidates As New List(Of ProcessInfo)()
            For Each item As ListViewItem In lvClosable.CheckedItems.Cast(Of ListViewItem)()
                Dim p = TryCast(item.Tag, ProcessInfo)
                If p IsNot Nothing Then candidates.Add(p)
            Next
            If candidates.Count = 0 AndAlso _lastScanResult IsNot Nothing Then
                candidates.AddRange(_lastScanResult.ClosableProcesses)
            End If
            If candidates.Count = 0 Then
                SetStatus("Bitte zuerst scannen oder schließbare Prozesse markieren.")
                Return
            End If

            SetInputsEnabled(False)
            btnCloseSelected.Enabled = False
            btnCloseAll.Enabled = False
            SetStatus("Senke Prioritäten (Below Normal)...")
            Try
                Dim effectiveSettings = _settings
                Dim result = Await Task.Run(Function() _booster.LowerPriorities(candidates, effectiveSettings))
                Dim msg = result.Message
                If Not result.StateSaved Then
                    msg &= " | " & String.Join("; ", result.Errors.Take(3))
                End If
                SetStatus(msg)
            Catch ex As Exception
                SetStatus("Priorität senken Fehler: " & ex.Message)
            Finally
                SetInputsEnabled(True)
                UpdateSessionUi()
                UpdateButtonStates()
            End Try
        End Sub

        Private Async Sub btnCloseSelected_Click(sender As Object, e As EventArgs)
            Dim checkedItems = lvClosable.CheckedItems.Cast(Of ListViewItem)().Select(Function(i) CType(i.Tag, ProcessInfo)).ToList()
            If checkedItems.Count = 0 Then Return

            Dim totalVram = checkedItems.Sum(Function(p) p.VRAM_MB)
            Dim totalRam = checkedItems.Sum(Function(p) p.WorkingSet_MB)
            Dim totalCpu = checkedItems.Sum(Function(p) p.CpuPercent)
            Dim nl = Environment.NewLine
            Dim msg = String.Format("{0} ausgewählte Prozesse wirklich beenden?{3}{3}VRAM: {1:F1} MB{3}RAM: {2:F1} MB{3}CPU (Summe, geschätzt): {4:F1} %{3}{3}Hinweis: Prozesse mit ungespeichertem Zustand (z. B. Browser/Editoren) können Daten verlieren.",
                checkedItems.Count, totalVram, totalRam, nl, totalCpu)
            Dim result = MessageBox.Show(msg, "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            If result <> DialogResult.Yes Then Return

            Await CloseProcesses(checkedItems)
        End Sub

        Private Async Sub btnCloseAll_Click(sender As Object, e As EventArgs)
            If _lastScanResult Is Nothing OrElse _lastScanResult.ClosableProcesses.Count = 0 Then Return

            Dim nl = Environment.NewLine
            Dim msg = String.Format("ALLE {0} schließbaren Prozesse beenden?{3}{3}VRAM: {1:F1} MB{3}RAM: {2:F1} MB{3}CPU (Summe, geschätzt): {4:F1} %{3}{3}Hinweis: Prozesse mit ungespeichertem Zustand (z. B. Browser/Editoren) können Daten verlieren.",
                _lastScanResult.ClosableProcesses.Count, _lastScanResult.TotalClosableVRAM_MB, _lastScanResult.TotalClosableRAM_MB, nl, _lastScanResult.TotalClosableCpuPercent)
            Dim result = MessageBox.Show(msg, "Bestätigen", MessageBoxButtons.YesNo, MessageBoxIcon.Warning)
            If result <> DialogResult.Yes Then Return

            Await CloseProcesses(_lastScanResult.ClosableProcesses)
        End Sub

        Private Async Function CloseProcesses(processes As List(Of ProcessInfo)) As Task
            SetInputsEnabled(False)
            btnCloseSelected.Enabled = False
            btnCloseAll.Enabled = False
            SetStatus("Beende Prozesse...")

            Try
                Dim closeSettings = _settings
                Dim closeResult = Await Task.Run(Function() ProcessScanner.CloseProcesses(processes, closeSettings))
                _lastCloseSnapshotPath = If(closeResult.SnapshotPath, "")

                Dim status = String.Format("Fertig. Geschlossen: {0}, Fehlgeschlagen: {1}, freigegeben: {2:F1} MB VRAM / {3:F1} MB RAM / ~{4:F1}% CPU",
                    closeResult.Closed, closeResult.Failed, closeResult.FreedMB, closeResult.FreedRamMB, closeResult.FreedCpuApprox)
                If Not String.IsNullOrEmpty(closeResult.SnapshotPath) Then
                    status &= " | Snapshot: " & Path.GetFileName(closeResult.SnapshotPath)
                End If
                SetStatus(status)

                Dim summary = String.Format("Geschlossen: {0}{5}Fehlgeschlagen: {1}{5}Freigegeben: {2:F1} MB VRAM / {3:F1} MB RAM / ~{4:F1}% CPU",
                    closeResult.Closed, closeResult.Failed, closeResult.FreedMB, closeResult.FreedRamMB, closeResult.FreedCpuApprox, Environment.NewLine)
                If Not String.IsNullOrEmpty(closeResult.SnapshotPath) Then
                    summary &= Environment.NewLine & Environment.NewLine & "Snapshot gespeichert:" & Environment.NewLine & closeResult.SnapshotPath
                End If
                MessageBox.Show(summary, "Prozesse beendet", MessageBoxButtons.OK, MessageBoxIcon.Information)

                If closeResult.Errors.Count > 0 Then
                    Dim errMsg = String.Join(Environment.NewLine, closeResult.Errors.Take(10))
                    MessageBox.Show(String.Format("Fehler beim Beenden:{0}{1}", Environment.NewLine, errMsg), "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
                End If
            Catch ex As Exception
                SetStatus("Fehler: " & ex.Message)
                MessageBox.Show(ex.Message, "Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                SetInputsEnabled(True)
                UpdateButtonStates()
            End Try

            ' Rescan to update lists
            btnScan.PerformClick()
        End Function

        Private Async Sub btnGameSession_Click(sender As Object, e As EventArgs)
            SetInputsEnabled(False)
            btnCloseSelected.Enabled = False
            btnCloseAll.Enabled = False
            Dim restoreMode = _booster.IsSessionActive OrElse _booster.HasPendingSessionFile()
            SetStatus(If(restoreMode, "Stelle Ausgangs-Energieprofil wieder her...", "Starte Game-Session..."))

            Try
                Dim result As SystemBooster.BoostResult
                If restoreMode Then
                    result = Await Task.Run(Function() _booster.RestoreSession())
                    _autoSessionOwned = False
                    _noGameSince = Nothing
                Else
                    result = Await Task.Run(Function() _booster.StartSession())
                    If result.Success AndAlso _booster.IsSessionActive AndAlso _settings.GameAboveNormalEnabled Then
                        Dim gameSettings = _settings
                        Dim gameRes = Await Task.Run(Function() _booster.RaiseGamePriorities(gameSettings))
                        If gameRes.Changed > 0 Then
                            result.Message &= " | Spiel-Prioritäten angehoben: " & gameRes.Changed
                        End If
                    End If
                End If

                If Not result.Success Then
                    SetStatus(result.Message)
                    MessageBox.Show(result.Message, "Game-Session: " & result.Status, MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Else
                    SetStatus(result.Message)
                End If
            Catch ex As Exception
                SetStatus("Game-Session Fehler: " & ex.Message)
                MessageBox.Show(ex.Message, "Game-Session Fehler", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                SetInputsEnabled(True)
                UpdateSessionUi()
                UpdateButtonStates()
            End Try
        End Sub

        Private Async Sub GamePollTimer_Tick(sender As Object, e As EventArgs)
            If _pollBusy OrElse _scanInProgress OrElse _quickBoostBusy Then Return
            If Not _settings.AutoSessionEnabled Then Return
            _pollBusy = True
            Try
                Dim pollSettings = _settings
                Dim games = Await Task.Run(Function() ProcessScanner.FindRunningGames(pollSettings))
                If Not _settings.AutoSessionEnabled Then Return

                If games IsNot Nothing AndAlso games.Count > 0 Then
                    _noGameSince = Nothing
                    If Not _booster.IsSessionActive AndAlso Not _booster.HasPendingActiveSessionFile() Then
                        Dim startResult = Await Task.Run(Function() _booster.StartSession())
                        If startResult.Success Then
                            _autoSessionOwned = True
                            Dim msg = "Auto-Session gestartet: " & startResult.Message & " | Spiel: " & games(0).NameKey
                            If _settings.GameAboveNormalEnabled AndAlso _booster.IsSessionActive Then
                                Dim gameSettings = _settings
                                Dim gameRes = Await Task.Run(Function() _booster.RaiseGamePriorities(gameSettings))
                                If gameRes.Changed > 0 Then msg &= " | Spiel-Priorität angehoben: " & gameRes.Changed
                            End If
                            SetStatus(msg)
                            UpdateSessionUi()
                        Else
                            SetStatus("Auto-Session Start fehlgeschlagen: " & startResult.Message)
                        End If
                    End If
                Else
                    If _booster.IsSessionActive AndAlso _autoSessionOwned Then
                        If Not _noGameSince.HasValue Then
                            _noGameSince = DateTime.UtcNow
                            SetStatus("Spiel beendet/Launcher-Phase - Auto-Restore in " & CInt(AutoRestoreGraceSeconds) & " s...")
                        ElseIf (DateTime.UtcNow - _noGameSince.Value).TotalSeconds >= AutoRestoreGraceSeconds Then
                            Dim restoreResult = Await Task.Run(Function() _booster.RestoreSession())
                            _autoSessionOwned = False
                            _noGameSince = Nothing
                            UpdateSessionUi()
                            SetStatus(If(restoreResult.Success, "Auto-Session beendet: " & restoreResult.Message, "Auto-Session Restore fehlgeschlagen: " & restoreResult.Message))
                        End If
                    Else
                        _noGameSince = Nothing
                    End If
                End If
            Catch ex As Exception
                SetStatus("Auto-Session Überwachung: " & ex.Message)
            Finally
                _pollBusy = False
            End Try
        End Sub

        Private Async Sub MainForm_Shown(sender As Object, e As EventArgs)
            If _settings.AutoSessionEnabled AndAlso _gamePollTimer IsNot Nothing Then
                _gamePollTimer.Enabled = True
            End If
            If _settings.QuickBoostHotkeyEnabled Then RegisterQuickBoostHotkey()

            If Not _booster.HasPendingSessionFile() Then Return

            btnGameSession.Enabled = False
            SetStatus("Prüfe offene Game-Session aus früherem Lauf...")
            Try
                Dim recovered As SystemBooster.BoostResult = Await Task.Run(Function() _booster.RecoverStaleSession())
                If recovered.Success Then
                    SetStatus(recovered.Message)
                    If recovered.Status.StartsWith("Wiederhergestellt", StringComparison.OrdinalIgnoreCase) Then
                        MessageBox.Show(recovered.Message, "Game-Session Recovery", MessageBoxButtons.OK, MessageBoxIcon.Information)
                    Else
                        MessageBox.Show(recovered.Message, "Game-Session Recovery", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    End If
                Else
                    SetStatus(recovered.Message)
                    MessageBox.Show(recovered.Message, "Game-Session Recovery fehlgeschlagen", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                End If
            Catch ex As Exception
                SetStatus("Recovery-Fehler: " & ex.Message)
                MessageBox.Show(ex.Message, "Game-Session Recovery fehlgeschlagen", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                btnGameSession.Enabled = True
                UpdateSessionUi()
            End Try
        End Sub

        Private Sub TrayOpen_Click(sender As Object, e As EventArgs)
            If Me.WindowState = FormWindowState.Minimized Then Me.WindowState = FormWindowState.Normal
            Me.Show()
            Me.Activate()
            Me.BringToFront()
        End Sub

        Private Sub TrayQuickBoost_Click(sender As Object, e As EventArgs)
            RunQuickBoost()
        End Sub

        Private Sub TrayRestore_Click(sender As Object, e As EventArgs)
            RestoreSessionFromUiAsync()
        End Sub

        Private Sub TrayExit_Click(sender As Object, e As EventArgs)
            Me.Close()
        End Sub

        Private Async Sub RestoreSessionFromUiAsync()
            If _quickBoostBusy OrElse _scanInProgress OrElse Not btnScan.Enabled Then
                SetStatus("Session Restore: bitte laufenden Vorgang abwarten.")
                Return
            End If
            If Not _booster.IsSessionActive AndAlso Not _booster.HasPendingSessionFile() Then
                SetStatus("Keine aktive Game-Session vorhanden.")
                Return
            End If
            SetInputsEnabled(False)
            btnCloseSelected.Enabled = False
            btnCloseAll.Enabled = False
            SetStatus("Stelle Session wieder her...")
            Try
                Dim result = Await Task.Run(Function() _booster.RestoreSession())
                _autoSessionOwned = False
                _noGameSince = Nothing
                SetStatus(result.Message)
                If Not result.Success Then
                    MessageBox.Show(result.Message, "Session Restore", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                End If
            Catch ex As Exception
                SetStatus("Session Restore Fehler: " & ex.Message)
                MessageBox.Show(ex.Message, "Session Restore", MessageBoxButtons.OK, MessageBoxIcon.Error)
            Finally
                SetInputsEnabled(True)
                UpdateSessionUi()
                UpdateButtonStates()
            End Try
        End Sub

        Private Sub MainForm_FormClosing(sender As Object, e As FormClosingEventArgs)
            If Not _booster.IsSessionActive Then Return

            Dim msg = "Game-Session ist noch aktiv (" & _booster.ActiveProfileName & ", vorher " & _booster.OriginalProfileName & ")." & Environment.NewLine & Environment.NewLine &
                "Ja = Ausgangsprofil jetzt wiederherstellen und beenden." & Environment.NewLine &
                "Nein = Session aktiv lassen (wird beim nächsten Start wiederhergestellt)." & Environment.NewLine &
                "Abbrechen = Beenden abbrechen."
            Dim answer = MessageBox.Show(msg, "Game-Session aktiv", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
            If answer = DialogResult.Cancel Then
                e.Cancel = True
                Return
            End If
            If answer = DialogResult.Yes Then
                Dim restored = _booster.RestoreSession()
                If Not restored.Success Then
                    MessageBox.Show("Ausgangsprofil konnte nicht wiederhergestellt werden:" & Environment.NewLine & restored.Message, "Game-Session", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    e.Cancel = True
                    Return
                End If
                _booster.IsSessionActive = False
                _autoSessionOwned = False
            End If
        End Sub

        ' ========== CUSTOM PAINT EVENTS ==========

        Private Sub OnDrawColumnHeader(sender As Object, e As DrawListViewColumnHeaderEventArgs)
            UiThemeHelper.DrawListViewHeader(sender, e)
        End Sub

        Private Sub OnDrawSubItemClosable(sender As Object, e As DrawListViewSubItemEventArgs)
            UiThemeHelper.DrawListViewSubItem(sender, e)
        End Sub

        Private Sub OnDrawSubItemProtected(sender As Object, e As DrawListViewSubItemEventArgs)
            UiThemeHelper.DrawListViewSubItem(sender, e)
        End Sub

    End Class

End Namespace
