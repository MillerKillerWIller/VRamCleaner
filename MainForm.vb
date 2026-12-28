Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Globalization
Imports System.IO
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Threading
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
        Private chkSessionTimer1ms As CheckBox
        Private chkBackgroundAffinity As CheckBox
        Private lblUserGameExes As Label
        Private txtUserGameExe As TextBox
        Private btnBrowseUserGame As Button
        Private btnAddUserGame As Button
        Private btnRemoveUserGame As Button
        Private lstUserGameExes As ListBox
        Private lblSettingsHint As Label
        Private btnLowerPriority As Button
        Private btnApplyAffinity As Button
        Private btnDiagnostics As Button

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
        Private _diagnosticsBusy As Boolean = False
        Private Const AutoPollIntervalMs As Integer = 5000

        ' Benchmark / A-B-Test
        Private btnBenchmark As Button
        Private chkBenchmarkGpu As CheckBox
        Private btnBenchmarkCancel As Button
        Private btnBenchmarkCopy As Button
        Private btnBenchmarkCalibrate As Button
        Private lblBenchmarkResult As Label
        Private _benchmarkBusy As Boolean = False
        Private _benchmarkCts As CancellationTokenSource
        Private _lastBenchmarkReport As String = ""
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
                Dim iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "VramClear.ico")
                If System.IO.File.Exists(iconPath) Then
                    Me.Icon = New Icon(iconPath)
                End If
            Catch
            End Try
            If Me.Icon Is Nothing Then
                Try
                    Me.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath)
                Catch
                End Try
            End If
            Me.Text = "VRAM-CleanStar Lite+"

            ' Tabs
            tabMain.BackColor = UiThemeHelper.ColorBg
            tabVram.BackColor = UiThemeHelper.ColorBg
            tabBenchmark.BackColor = UiThemeHelper.ColorBg
            panelBenchmarkTop.BackColor = UiThemeHelper.ColorBg
            UiThemeHelper.StyleTabControl(tabMain)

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
            UiThemeHelper.StyleListView(lvBenchmarkDetails)
            lvBenchmarkDetails.MultiSelect = False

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
            AddHandler lvBenchmarkDetails.DrawColumnHeader, AddressOf OnDrawColumnHeader
            AddHandler lvBenchmarkDetails.DrawSubItem, AddressOf OnDrawSubItemBenchmark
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
            panelTop.Height = 252

            chkAutoGameDetect = New CheckBox With {
                .Name = "chkAutoGameDetect",
                .Text = "Auto-Spielerkennung",
                .Location = New Point(16, 102),
                .AutoSize = True
            }
            chkAutoSession = New CheckBox With {
                .Name = "chkAutoSession",
                .Text = "Auto-Session",
                .Location = New Point(178, 102),
                .AutoSize = True
            }
            chkQuickBoostHotkey = New CheckBox With {
                .Name = "chkQuickBoostHotkey",
                .Text = "Hotkey Ctrl+Alt+B",
                .Location = New Point(310, 102),
                .AutoSize = True
            }
            chkGameAboveNormal = New CheckBox With {
                .Name = "chkGameAboveNormal",
                .Text = "Spiel Above Normal",
                .Location = New Point(460, 102),
                .AutoSize = True
            }
            chkSessionTimer1ms = New CheckBox With {
                .Name = "chkSessionTimer1ms",
                .Text = "Session Timer 1 ms",
                .Location = New Point(610, 102),
                .AutoSize = True
            }
            chkBackgroundAffinity = New CheckBox With {
                .Name = "chkBackgroundAffinity",
                .Text = "Hintergrund-Affinität",
                .Location = New Point(750, 102),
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
                .Text = "Priorität/Affinität wirken nur auf markierte oder erkannte schließbare Hintergrundprozesse. Diagnose ist rein lesend.",
                .Location = New Point(690, 174),
                .Size = New Size(414, 62)
            }
            btnLowerPriority = New Button With {
                .Name = "btnLowerPriority",
                .Text = "Priorität senken",
                .Location = New Point(684, 131),
                .Size = New Size(194, 36),
                .Enabled = False
            }
            btnApplyAffinity = New Button With {
                .Name = "btnApplyAffinity",
                .Text = "Affinität begrenzen",
                .Location = New Point(886, 131),
                .Size = New Size(204, 36),
                .Enabled = False
            }
            btnDiagnostics = New Button With {
                .Name = "btnDiagnostics",
                .Text = "Diagnose",
                .Location = New Point(548, 176),
                .Size = New Size(130, 36)
            }
            lstUserGameExes = New ListBox With {
                .Name = "lstUserGameExes",
                .Location = New Point(16, 176),
                .Size = New Size(520, 60),
                .SelectionMode = SelectionMode.One,
                .HorizontalScrollbar = True
            }

            panelTop.Controls.Add(chkAutoGameDetect)
            panelTop.Controls.Add(chkAutoSession)
            panelTop.Controls.Add(chkQuickBoostHotkey)
            panelTop.Controls.Add(chkGameAboveNormal)
            panelTop.Controls.Add(chkSessionTimer1ms)
            panelTop.Controls.Add(chkBackgroundAffinity)
            panelTop.Controls.Add(lblUserGameExes)
            panelTop.Controls.Add(txtUserGameExe)
            panelTop.Controls.Add(btnBrowseUserGame)
            panelTop.Controls.Add(btnAddUserGame)
            panelTop.Controls.Add(btnRemoveUserGame)
            panelTop.Controls.Add(lblSettingsHint)
            panelTop.Controls.Add(lstUserGameExes)
            panelTop.Controls.Add(btnLowerPriority)
            panelTop.Controls.Add(btnApplyAffinity)
            panelTop.Controls.Add(btnDiagnostics)

            ' Erweiterte Optik
            UiThemeHelper.StyleCheckBox(chkAutoGameDetect)
            UiThemeHelper.StyleCheckBox(chkAutoSession)
            UiThemeHelper.StyleCheckBox(chkQuickBoostHotkey)
            UiThemeHelper.StyleCheckBox(chkGameAboveNormal)
            UiThemeHelper.StyleCheckBox(chkSessionTimer1ms)
            UiThemeHelper.StyleCheckBox(chkBackgroundAffinity)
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
            UiThemeHelper.StyleRoundedButton(btnApplyAffinity,
                Color.FromArgb(139, 92, 246),
                Color.FromArgb(124, 58, 237),
                Color.FromArgb(109, 40, 217))
            UiThemeHelper.StyleRoundedButton(btnDiagnostics,
                Color.FromArgb(82, 82, 91),
                Color.FromArgb(63, 63, 70),
                Color.FromArgb(39, 39, 42))

            btnBrowseUserGame.Size = New Size(100, 36)
            btnAddUserGame.Size = New Size(108, 36)
            btnRemoveUserGame.Size = New Size(100, 36)
            btnLowerPriority.Size = New Size(194, 36)
            btnApplyAffinity.Size = New Size(204, 36)
            btnDiagnostics.Size = New Size(130, 36)
            Dim smallButtonFont As New Font(UiThemeHelper.FontFamilyName, 8.5F, FontStyle.Bold, GraphicsUnit.Point)
            btnBrowseUserGame.Font = smallButtonFont
            btnAddUserGame.Font = smallButtonFont
            btnRemoveUserGame.Font = smallButtonFont

            ' Benchmark / A/B-Test (eigene Zeile unter den Einstellungen, keine Überlappung)
            btnBenchmark = New Button With {
                .Name = "btnBenchmark",
                .Text = "Benchmark / A/B-Test",
                .Location = New Point(0, 6),
                .Size = New Size(170, 44)
            }
            chkBenchmarkGpu = New CheckBox With {
                .Name = "chkBenchmarkGpu",
                .Text = "GPU-Testfenster einbeziehen",
                .Location = New Point(184, 19),
                .AutoSize = True,
                .Checked = True
            }
            btnBenchmarkCancel = New Button With {
                .Name = "btnBenchmarkCancel",
                .Text = "Abbrechen",
                .Location = New Point(388, 6),
                .Size = New Size(96, 44),
                .Enabled = False
            }
            btnBenchmarkCopy = New Button With {
                .Name = "btnBenchmarkCopy",
                .Text = "Report kopieren",
                .Location = New Point(492, 6),
                .Size = New Size(120, 44),
                .Enabled = False
            }
            btnBenchmarkCalibrate = New Button With {
                .Name = "btnBenchmarkCalibrate",
                .Text = "Kalibrierung...",
                .Location = New Point(0, 56),
                .Size = New Size(170, 44)
            }
            lblBenchmarkResult = New Label With {
                .Name = "lblBenchmarkResult",
                .Text = "Benchmark: noch nicht ausgeführt (A/B/B/A paarig, ehrlich gemessen).",
                .Location = New Point(184, 54),
                .Size = New Size(896, 94),
                .Anchor = AnchorStyles.Top Or AnchorStyles.Left Or AnchorStyles.Right,
                .AutoSize = False,
                .TextAlign = ContentAlignment.MiddleLeft
            }
            panelBenchmarkTop.Controls.Add(btnBenchmark)
            panelBenchmarkTop.Controls.Add(chkBenchmarkGpu)
            panelBenchmarkTop.Controls.Add(btnBenchmarkCancel)
            panelBenchmarkTop.Controls.Add(btnBenchmarkCopy)
            panelBenchmarkTop.Controls.Add(btnBenchmarkCalibrate)
            panelBenchmarkTop.Controls.Add(lblBenchmarkResult)
            UiThemeHelper.StyleRoundedButton(btnBenchmark,
                Color.FromArgb(20, 184, 166),
                Color.FromArgb(13, 148, 136),
                Color.FromArgb(15, 118, 110))
            UiThemeHelper.StyleRoundedButton(btnBenchmarkCancel,
                UiThemeHelper.ColorAccentCloseAll,
                UiThemeHelper.ColorAccentCloseAllHover,
                UiThemeHelper.ColorAccentCloseAllPressed)
            UiThemeHelper.StyleRoundedButton(btnBenchmarkCopy,
                Color.FromArgb(82, 82, 91),
                Color.FromArgb(63, 63, 70),
                Color.FromArgb(39, 39, 42))
            UiThemeHelper.StyleRoundedButton(btnBenchmarkCalibrate,
                Color.FromArgb(82, 82, 91),
                Color.FromArgb(63, 63, 70),
                Color.FromArgb(39, 39, 42))
            UiThemeHelper.StyleCheckBox(chkBenchmarkGpu)
            UiThemeHelper.StyleLabelMuted(lblBenchmarkResult)
            btnBenchmark.Font = smallButtonFont
            btnBenchmarkCancel.Font = smallButtonFont
            btnBenchmarkCopy.Font = smallButtonFont
            btnBenchmarkCalibrate.Font = smallButtonFont
            lblBenchmarkResult.Font = New Font(UiThemeHelper.FontFamilyName, 7.5F, FontStyle.Regular, GraphicsUnit.Point)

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
            AddHandler chkSessionTimer1ms.CheckedChanged, AddressOf chkSessionTimer1ms_CheckedChanged
            AddHandler chkBackgroundAffinity.CheckedChanged, AddressOf chkBackgroundAffinity_CheckedChanged

            AddHandler txtUserGameExe.KeyDown, AddressOf txtUserGameExe_KeyDown
            AddHandler btnBrowseUserGame.Click, AddressOf btnBrowseUserGame_Click
            AddHandler btnAddUserGame.Click, AddressOf btnAddUserGame_Click
            AddHandler btnRemoveUserGame.Click, AddressOf btnRemoveUserGame_Click
            AddHandler btnLowerPriority.Click, AddressOf btnLowerPriority_Click
            AddHandler btnApplyAffinity.Click, AddressOf btnApplyAffinity_Click
            AddHandler btnDiagnostics.Click, AddressOf btnDiagnostics_Click
            AddHandler btnBenchmark.Click, AddressOf btnBenchmark_Click
            AddHandler btnBenchmarkCancel.Click, AddressOf btnBenchmarkCancel_Click
            AddHandler btnBenchmarkCopy.Click, AddressOf btnBenchmarkCopy_Click
            AddHandler btnBenchmarkCalibrate.Click, AddressOf btnBenchmarkCalibrate_Click
            AddHandler lvBenchmarkDetails.Resize, AddressOf BenchmarkList_Resize
            AddHandler tabMain.SelectedIndexChanged, AddressOf TabMain_SelectedIndexChanged
        End Sub

        Private Sub SetupUI()
            ' Double buffering für ListViews (via Reflection da Protected)
            GetType(ListView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic Or BindingFlags.Instance Or BindingFlags.SetProperty,
                Nothing, lvClosable, New Object() {True})
            GetType(ListView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic Or BindingFlags.Instance Or BindingFlags.SetProperty,
                Nothing, lvProtected, New Object() {True})
            GetType(ListView).InvokeMember("DoubleBuffered",
                BindingFlags.NonPublic Or BindingFlags.Instance Or BindingFlags.SetProperty,
                Nothing, lvBenchmarkDetails, New Object() {True})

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

            ' lvBenchmarkDetails: Metrik, Vorher/Baseline, Nachher/Boosted, Delta, Status/Plan
            chBenchmarkDelta.TextAlign = HorizontalAlignment.Right
            ResizeBenchmarkColumns()
        End Sub

        Private Sub BenchmarkList_Resize(sender As Object, e As EventArgs)
            ResizeBenchmarkColumns()
        End Sub

        Private Sub TabMain_SelectedIndexChanged(sender As Object, e As EventArgs)
            ResizeBenchmarkColumns()
        End Sub

        Private Sub ResizeBenchmarkColumns()
            Dim w = lvBenchmarkDetails.ClientSize.Width
            If w < 400 Then w = lvBenchmarkDetails.Width
            If w < 400 Then Return
            Const metricW As Integer = 160
            Const deltaW As Integer = 155
            Dim statusW = Math.Max(200, Math.Min(340, w - metricW - deltaW - 380))
            Dim sideW = Math.Max(150, (w - metricW - deltaW - statusW) \ 2)
            statusW = Math.Max(100, w - metricW - deltaW - sideW * 2)
            chBenchmarkMetric.Width = metricW
            chBenchmarkBaseline.Width = sideW
            chBenchmarkBoosted.Width = sideW
            chBenchmarkDelta.Width = deltaW
            chBenchmarkStatus.Width = statusW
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
                chkSessionTimer1ms.Checked = _settings.SessionTimer1msEnabled
                chkBackgroundAffinity.Checked = _settings.BackgroundAffinityEnabled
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
            _settings.SessionTimer1msEnabled = chkSessionTimer1ms.Checked
            _settings.BackgroundAffinityEnabled = chkBackgroundAffinity.Checked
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

        Private Sub chkSessionTimer1ms_CheckedChanged(sender As Object, e As EventArgs)
            If _loadingSettings Then Return
            SaveSettingsFromUi()
            If Not chkSessionTimer1ms.Checked AndAlso TimerResolutionHelper.IsActive Then
                Dim msg As String = ""
                Try
                    TimerResolutionHelper.TryDeactivate(msg)
                Catch ex As Exception
                    msg = "Timer-Auflösung 1 ms Beenden-Fehler: " & ex.Message
                End Try
                If Not String.IsNullOrEmpty(msg) Then SetStatus(msg)
            ElseIf chkSessionTimer1ms.Checked Then
                SetStatus("Session-Timer 1 ms: wird bei der nächsten Game-Session angefordert.")
            End If
            RefreshStatusText()
        End Sub

        Private Sub chkBackgroundAffinity_CheckedChanged(sender As Object, e As EventArgs)
            If _loadingSettings Then Return
            SaveSettingsFromUi()
            UpdateButtonStates()
            If chkBackgroundAffinity.Checked Then
                SetStatus("Hintergrund-Affinität aktiviert: 'Affinität begrenzen' wirkt auf markierte oder erkannte schließbare Prozesse.")
            Else
                SetStatus("Hintergrund-Affinität deaktiviert (bereits gesetzte Affinitäten bleiben bis zum Session-Restore).")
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
                Dim timerMsg As String = ""
                TimerResolutionHelper.TryDeactivate(timerMsg)
            Catch
            End Try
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
            btnApplyAffinity.Enabled = enabled
            btnDiagnostics.Enabled = enabled
            btnAddUserGame.Enabled = enabled
            btnRemoveUserGame.Enabled = enabled
            btnBrowseUserGame.Enabled = enabled
            txtUserGameExe.Enabled = enabled
            lstUserGameExes.Enabled = enabled
            btnBenchmark.Enabled = enabled
            btnBenchmarkCalibrate.Enabled = enabled
            chkBenchmarkGpu.Enabled = enabled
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
            If _scanInProgress OrElse _benchmarkBusy Then Return False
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
            If _quickBoostBusy OrElse _scanInProgress OrElse _benchmarkBusy OrElse Not btnScan.Enabled Then Return
            _quickBoostBusy = True
            Try
                Dim scanOk = Await RunScanCoreAsync(True)
                If Not scanOk OrElse _lastScanResult Is Nothing Then Return

                SetStatus("Quick Boost: Starte Session und senke Prioritäten...")
                Dim sessionMsg As String = ""
                If Not _booster.IsSessionActive AndAlso Not _booster.HasPendingActiveSessionFile() Then
                    Dim startSettings = _settings
                    Dim startResult = Await Task.Run(Function() _booster.StartSession(startSettings))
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
            btnApplyAffinity.Enabled = btnScan.Enabled AndAlso _settings.BackgroundAffinityEnabled AndAlso (hasChecked OrElse hasClosable)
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

        Private Async Sub btnApplyAffinity_Click(sender As Object, e As EventArgs)
            If Not _settings.BackgroundAffinityEnabled Then
                SetStatus("Hintergrund-Affinität ist deaktiviert (Kontrollkästchen aktivieren).")
                Return
            End If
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
            SetStatus("Begrenze Hintergrund-Affinität auf obere Kerne...")
            Try
                Dim effectiveSettings = _settings
                Dim result = Await Task.Run(Function() _booster.ApplyBackgroundAffinity(candidates, effectiveSettings))
                Dim msg = result.Message
                If result.Errors.Count > 0 Then
                    msg &= " | " & String.Join("; ", result.Errors.Take(3))
                End If
                SetStatus(msg)
            Catch ex As Exception
                SetStatus("Affinität Fehler: " & ex.Message)
            Finally
                SetInputsEnabled(True)
                UpdateSessionUi()
                UpdateButtonStates()
            End Try
        End Sub

        Private Async Sub btnDiagnostics_Click(sender As Object, e As EventArgs)
            If _diagnosticsBusy Then Return
            _diagnosticsBusy = True
            btnDiagnostics.Enabled = False
            SetStatus("Erstelle System-Diagnose (nur lesend)...")
            Try
                Dim report = Await Task.Run(Function() SystemDiagnostics.BuildReport())
                ShowDiagnosticsDialog(report)
                SetStatus("System-Diagnose erstellt (nur lesend).")
            Catch ex As Exception
                SetStatus("Diagnose Fehler: " & ex.Message)
            Finally
                _diagnosticsBusy = False
                btnDiagnostics.Enabled = True
            End Try
        End Sub

        Private Sub ShowDiagnosticsDialog(report As String)
            Using dlg As New Form()
                dlg.Text = "System-Diagnose (nur lesend)"
                dlg.StartPosition = FormStartPosition.CenterParent
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog
                dlg.MaximizeBox = False
                dlg.MinimizeBox = False
                dlg.ShowIcon = False
                dlg.ClientSize = New Size(720, 500)
                dlg.BackColor = UiThemeHelper.ColorBg
                dlg.ForeColor = UiThemeHelper.ColorTextPrimary
                dlg.Font = UiThemeHelper.FontBody

                Dim txt As New TextBox With {
                    .Multiline = True,
                    .ReadOnly = True,
                    .ScrollBars = ScrollBars.Vertical,
                    .WordWrap = True,
                    .Text = report,
                    .Location = New Point(12, 12),
                    .Size = New Size(696, 430),
                    .BackColor = UiThemeHelper.ColorCard,
                    .ForeColor = UiThemeHelper.ColorTextPrimary,
                    .BorderStyle = BorderStyle.FixedSingle,
                    .Font = New Font("Consolas", 9.5F, FontStyle.Regular, GraphicsUnit.Point)
                }
                Dim btnCopy As New Button With {
                    .Text = "Kopieren",
                    .Location = New Point(468, 452),
                    .Size = New Size(120, 36)
                }
                Dim btnClose As New Button With {
                    .Text = "Schließen",
                    .Location = New Point(600, 452),
                    .Size = New Size(108, 36)
                }
                UiThemeHelper.StyleRoundedButton(btnCopy,
                    UiThemeHelper.ColorAccentScan,
                    UiThemeHelper.ColorAccentScanHover,
                    UiThemeHelper.ColorAccentScanPressed)
                UiThemeHelper.StyleRoundedButton(btnClose,
                    Color.FromArgb(82, 82, 91),
                    Color.FromArgb(63, 63, 70),
                    Color.FromArgb(39, 39, 42))
                btnCopy.Size = New Size(120, 36)
                btnClose.Size = New Size(108, 36)
                dlg.AcceptButton = btnClose
                dlg.CancelButton = btnClose
                AddHandler btnCopy.Click,
                    Sub(s, ev)
                        Try
                            Clipboard.SetText(report)
                            btnCopy.Text = "Kopiert"
                        Catch ex As Exception
                            MessageBox.Show(dlg, "Kopieren fehlgeschlagen: " & ex.Message, "Diagnose", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                        End Try
                    End Sub
                AddHandler btnClose.Click, Sub(s, ev) dlg.Close()
                dlg.Controls.Add(txt)
                dlg.Controls.Add(btnCopy)
                dlg.Controls.Add(btnClose)
                dlg.ShowDialog(Me)
            End Using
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
                    Dim startSettings = _settings
                    result = Await Task.Run(Function() _booster.StartSession(startSettings))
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
            If _pollBusy OrElse _scanInProgress OrElse _quickBoostBusy OrElse _benchmarkBusy Then Return
            If Not _settings.AutoSessionEnabled Then Return
            _pollBusy = True
            Try
                Dim pollSettings = _settings
                Dim games = Await Task.Run(Function() ProcessScanner.FindRunningGames(pollSettings))
                If Not _settings.AutoSessionEnabled Then Return

                If games IsNot Nothing AndAlso games.Count > 0 Then
                    _noGameSince = Nothing
                    If Not _booster.IsSessionActive AndAlso Not _booster.HasPendingActiveSessionFile() Then
                        Dim startResult = Await Task.Run(Function() _booster.StartSession(pollSettings))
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

        ' Guard-Flags für asynchronen Close nach Session-Restore (kein UI-Freeze mehr)
        Private _allowClose As Boolean
        Private _closeRestoreRunning As Boolean

        Private Async Sub MainForm_FormClosing(sender As Object, e As FormClosingEventArgs)
            If _allowClose Then Return
            If _benchmarkBusy Then
                If _benchmarkCts IsNot Nothing AndAlso Not _benchmarkCts.IsCancellationRequested Then _benchmarkCts.Cancel()
                e.Cancel = True
                SetStatus("Benchmark wird abgebrochen – Session wird wiederhergestellt, bitte danach erneut schließen.")
                Return
            End If
            If Not _booster.IsSessionActive Then Return

            If _closeRestoreRunning Then
                e.Cancel = True
                Return
            End If

            Dim msg = "Game-Session ist noch aktiv (" & _booster.ActiveProfileName & ", vorher " & _booster.OriginalProfileName & ")." & Environment.NewLine & Environment.NewLine &
                "Ja = Ausgangsprofil jetzt wiederherstellen und beenden." & Environment.NewLine &
                "Nein = Session aktiv lassen (wird beim nächsten Start wiederhergestellt)." & Environment.NewLine &
                "Abbrechen = Beenden abbrechen."
            Dim answer = MessageBox.Show(msg, "Game-Session aktiv", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question)
            If answer = DialogResult.Cancel Then
                e.Cancel = True
                Return
            End If
            If answer <> DialogResult.Yes Then Return

            ' Ja: Restore asynchron; Formular bleibt offen, bis Restore + Timer-Deaktivierung fertig sind
            e.Cancel = True
            _closeRestoreRunning = True
            If _gamePollTimer IsNot Nothing Then _gamePollTimer.Stop()
            SetInputsEnabled(False)
            SetStatus("Stelle Session wieder her und beende...")
            Try
                Dim restored = Await Task.Run(Function() _booster.RestoreSession())
                Dim timerMsg As String = ""
                TimerResolutionHelper.TryDeactivate(timerMsg)
                _closeRestoreRunning = False

                If Not restored.Success Then
                    SetInputsEnabled(True)
                    MessageBox.Show("Ausgangsprofil konnte nicht wiederhergestellt werden:" & Environment.NewLine & restored.Message, "Game-Session", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                    SetStatus("Session-Restore fehlgeschlagen: " & restored.Message)
                    Return
                End If

                _booster.IsSessionActive = False
                _autoSessionOwned = False
                _allowClose = True
                Me.Close()
            Catch ex As Exception
                _closeRestoreRunning = False
                SetInputsEnabled(True)
                MessageBox.Show("Session Restore Fehler: " & ex.Message, "Game-Session", MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Sub

        ' ========== BENCHMARK / A-B-TEST ==========

        Private Sub PopulateBenchmarkListView(comparison As BenchmarkComparison)
            lvBenchmarkDetails.BeginUpdate()
            Try
                lvBenchmarkDetails.Items.Clear()
                If comparison Is Nothing OrElse comparison.Baseline Is Nothing OrElse comparison.Boosted Is Nothing Then Return
                Dim b = comparison.Baseline
                Dim bo = comparison.Boosted
                Dim inv = CultureInfo.InvariantCulture
                Dim bGpuOk = b.GpuTestIncluded AndAlso b.GpuTestFps > 0.0
                Dim boGpuOk = bo.GpuTestIncluded AndAlso bo.GpuTestFps > 0.0
                Dim bothGpu = bGpuOk AndAlso boGpuOk

                AddBenchmarkDetailRow("CPU",
                    String.Format(inv, "{0:F1} Index", b.CpuScore),
                    String.Format(inv, "{0:F1} Index", bo.CpuScore),
                    FormatDeltaPercent(comparison.CpuDeltaPct),
                    BuildCvStatus("CPU", Math.Max(b.CpuDispersionCvPct, bo.CpuDispersionCvPct)))
                AddBenchmarkDetailRow("RAM-Seq",
                    String.Format(inv, "{0:F1} MB/s", b.MemoryScore),
                    String.Format(inv, "{0:F1} MB/s", bo.MemoryScore),
                    FormatDeltaPercent(comparison.MemoryDeltaPct),
                    BuildCvStatus("RAM", Math.Max(b.MemoryDispersionCvPct, bo.MemoryDispersionCvPct)))
                AddBenchmarkDetailRow("RAM-Random",
                    String.Format(inv, "{0:F1} MB/s", b.MemoryRandomScore),
                    String.Format(inv, "{0:F1} MB/s", bo.MemoryRandomScore),
                    FormatDeltaPercent(BenchmarkMath.DeltaPct(b.MemoryRandomScore, bo.MemoryRandomScore)),
                    BuildCvStatus("RAM-Random", Math.Max(b.MemoryRandomCvPct, bo.MemoryRandomCvPct)))

                Dim gpuStatus As String
                If bothGpu Then
                    gpuStatus = BuildCvStatus("GPU", Math.Max(b.GpuDispersionCvPct, bo.GpuDispersionCvPct))
                ElseIf b.GpuTestIncluded OrElse bo.GpuTestIncluded Then
                    gpuStatus = "GPU-Test fehlgeschlagen"
                Else
                    gpuStatus = "GPU-Test aus"
                End If
                AddBenchmarkDetailRow("GPU-FPS", GpuFpsText(b), GpuFpsText(bo),
                    If(bothGpu, FormatDeltaPercent(comparison.FpsDeltaPct), "—"), gpuStatus)
                AddBenchmarkDetailRow("Avg (ms)", GpuMsText(bGpuOk, b.FrameTimeAvgMs), GpuMsText(boGpuOk, bo.FrameTimeAvgMs),
                    If(bothGpu, FormatDeltaPercent(BenchmarkMath.DeltaPct(b.FrameTimeAvgMs, bo.FrameTimeAvgMs)), "—"), "niedriger = besser")
                AddBenchmarkDetailRow("P95 (ms)", GpuMsText(bGpuOk, b.FrameTimeP95Ms), GpuMsText(boGpuOk, bo.FrameTimeP95Ms),
                    If(bothGpu, FormatDeltaPercent(BenchmarkMath.DeltaPct(b.FrameTimeP95Ms, bo.FrameTimeP95Ms)), "—"), "niedriger = besser")
                AddBenchmarkDetailRow("P99 (ms)", GpuMsText(bGpuOk, b.FrameTimeP99Ms), GpuMsText(boGpuOk, bo.FrameTimeP99Ms),
                    If(bothGpu, FormatDeltaPercent(comparison.P99DeltaPct), "—"), "niedriger = besser")
                AddBenchmarkDetailRow("P99.9 (ms)", GpuMsText(bGpuOk, b.FrameTimeP999Ms), GpuMsText(boGpuOk, bo.FrameTimeP999Ms),
                    If(bothGpu, FormatDeltaPercent(BenchmarkMath.DeltaPct(b.FrameTimeP999Ms, bo.FrameTimeP999Ms)), "—"), "niedriger = besser")
                Dim maxDeltaText As String = "—"
                If bothGpu Then
                    Dim maxPct = BenchmarkMath.DeltaPct(b.FrameTimeMaxMs, bo.FrameTimeMaxMs)
                    Dim maxDiff = bo.FrameTimeMaxMs - b.FrameTimeMaxMs
                    maxDeltaText = FormatDeltaPercent(maxPct) & String.Format(inv, " ({0:+0.00;-0.00;0.00} ms)", maxDiff)
                End If
                AddBenchmarkDetailRow("Max-Delta (ms)", GpuMsText(bGpuOk, b.FrameTimeMaxMs), GpuMsText(boGpuOk, bo.FrameTimeMaxMs),
                    maxDeltaText, "Frame Max | niedriger = besser")

                AddBenchmarkDetailRow("PowerPlan", PowerPlanText(b), PowerPlanText(bo),
                    If(bo.PowerPlanChanged, "gewechselt", "unverändert"),
                    BenchmarkListPowerPlanStatus(bo))
                AddBenchmarkDetailRow("NOISY / UNSTABLE",
                    If(b.NoisyFlag, "NOISY / UNSTABLE", "STABIL"),
                    If(bo.NoisyFlag, "NOISY / UNSTABLE", "STABIL"),
                    If(comparison.IsNoisy, "auffällig", "ok"),
                    comparison.NoiseStatusText & " – " & BenchmarkMath.BuildNoiseReasonText(comparison))
            Finally
                lvBenchmarkDetails.EndUpdate()
            End Try
        End Sub

        Private Sub AddBenchmarkDetailRow(metric As String, baselineText As String, boostedText As String, deltaText As String, statusText As String)
            Dim item As New ListViewItem(metric)
            item.SubItems.Add(baselineText)
            item.SubItems.Add(boostedText)
            item.SubItems.Add(deltaText)
            item.SubItems.Add(statusText)
            lvBenchmarkDetails.Items.Add(item)
        End Sub

        Private Shared Function FormatDeltaPercent(pct As Double) As String
            Return pct.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) & " %"
        End Function

        Private Shared Function BuildCvStatus(metricLabel As String, cv As Double) As String
            Return String.Format(CultureInfo.InvariantCulture, "{0}-CV max {1:F1}% | {2}",
                metricLabel, cv, If(cv > BenchmarkMath.NoiseCvThresholdPct, "NOISY / UNSTABLE", "STABIL"))
        End Function

        Private Shared Function GpuFpsText(run As BenchmarkRunResult) As String
            If run Is Nothing Then Return "—"
            If run.GpuTestIncluded AndAlso run.GpuTestFps > 0.0 Then
                Return run.GpuTestFps.ToString("F1", CultureInfo.InvariantCulture) & " FPS"
            End If
            Return If(run.GpuTestIncluded, "fehlgeschlagen", "aus")
        End Function

        Private Shared Function GpuMsText(gpuOk As Boolean, value As Double) As String
            If gpuOk Then Return value.ToString("F2", CultureInfo.InvariantCulture) & " ms"
            Return "—"
        End Function

        Private Shared Function PowerPlanText(run As BenchmarkRunResult) As String
            If run Is Nothing Then Return "?"
            Dim planName = If(String.IsNullOrWhiteSpace(run.PowerPlanName), "?", run.PowerPlanName)
            Dim planGuid = If(String.IsNullOrWhiteSpace(run.PowerPlanGuid), "?", run.PowerPlanGuid)
            If planGuid.Length >= 8 Then planGuid = planGuid.Substring(0, 8)
            Return planName & " [" & planGuid & "]"
        End Function

        Private Shared Function BenchmarkListPowerPlanStatus(run As BenchmarkRunResult) As String
            If run Is Nothing Then Return "keine Daten"
            If run.PowerPlanChanged Then Return "PowerPlanChanged=True – Energieprofil gewechselt"
            If run.SessionBoostActive Then Return "PowerPlanChanged=False – Kriterien erfüllt (No-op)"
            Return "PowerPlanChanged=False – Session-Boost nicht aktiv"
        End Function

        Private Async Sub btnBenchmark_Click(sender As Object, e As EventArgs)
            If _benchmarkBusy OrElse _scanInProgress OrElse _quickBoostBusy Then Return
            _benchmarkBusy = True
            _lastBenchmarkReport = ""
            btnBenchmarkCopy.Text = "Report kopieren"
            btnBenchmarkCopy.Enabled = False
            _benchmarkCts = New CancellationTokenSource()
            Dim token = _benchmarkCts.Token
            Dim includeGpu = chkBenchmarkGpu.Checked
            Dim settings = _settings
            Dim canceled As Boolean = False
            btnBenchmarkCancel.Enabled = True
            SetInputsEnabled(False)
            btnBenchmark.Enabled = False
            btnBenchmarkCalibrate.Enabled = False
            chkBenchmarkGpu.Enabled = False
            lblBenchmarkResult.Text = "Benchmark läuft: Vorbedingungen prüfen..."
            Try
                SetStatus("Benchmark: prüfe offene Alt-Session...")
                If _booster.IsSessionActive Then
                    Dim pre = Await Task.Run(Function() _booster.RestoreSession())
                    _autoSessionOwned = False
                    _noGameSince = Nothing
                    If Not pre.Success Then Throw New InvalidOperationException("Vorhandene Session konnte nicht wiederhergestellt werden: " & pre.Message)
                ElseIf _booster.HasPendingSessionFile() Then
                    Dim pre = Await Task.Run(Function() _booster.RecoverStaleSession())
                    If Not pre.Success Then Throw New InvalidOperationException("Offene Alt-Session konnte nicht wiederhergestellt werden: " & pre.Message)
                End If
                UpdateSessionUi()
                token.ThrowIfCancellationRequested()

                Dim overlays = Await Task.Run(Function() SystemDiagnostics.GetOverlayHints())
                Dim diag = Await Task.Run(Function() SystemDiagnostics.BuildReport())
                token.ThrowIfCancellationRequested()

                ' Paarige A/B/B/A-Sequenz: Baseline, Boosted, Boosted, Baseline
                Dim sequence = BenchmarkRunner.BuildAbbaSequence()
                Dim baselineRuns As New List(Of BenchmarkRunResult)()
                Dim boostedRuns As New List(Of BenchmarkRunResult)()
                Dim boostWarning As String = ""
                Dim boostPlanChanged As Boolean = False
                Dim sessionGroupId = Guid.NewGuid().ToString("N")
                For stepIdx As Integer = 0 To sequence.Length - 1
                    token.ThrowIfCancellationRequested()
                    Dim stepLabel = sequence(stepIdx)
                    Dim isBoostStep = String.Equals(stepLabel, "Boosted", StringComparison.Ordinal)
                    If isBoostStep Then
                        If Not _booster.IsSessionActive Then
                            SetStatus(String.Format(CultureInfo.InvariantCulture, "Benchmark: aktiviere Session-Boost ({0}/4)...", stepIdx + 1))
                            Dim startRes = Await Task.Run(Function() _booster.StartSession(settings))
                            If startRes.Success Then
                                boostWarning = ""
                                boostPlanChanged = startRes.PowerPlanChanged
                            Else
                                boostWarning = "Session-Boost nicht verfügbar: " & If(startRes.Message, startRes.Status)
                                boostPlanChanged = False
                            End If
                        End If
                    Else
                        If _booster.IsSessionActive OrElse _booster.HasPendingSessionFile() Then
                            SetStatus(String.Format(CultureInfo.InvariantCulture, "Benchmark: stelle Baseline her ({0}/4)...", stepIdx + 1))
                            Dim restRes = Await Task.Run(Function() _booster.RestoreSession())
                            If Not restRes.Success Then Throw New InvalidOperationException("Session-Restore vor Baseline fehlgeschlagen: " & restRes.Message)
                        End If
                        Dim tMsg As String = ""
                        TimerResolutionHelper.TryDeactivate(tMsg)
                    End If
                    UpdateSessionUi()
                    token.ThrowIfCancellationRequested()

                    Dim runIndex As Integer = If(isBoostStep, boostedRuns.Count + 1, baselineRuns.Count + 1)
                    Dim boostActive = _booster.IsSessionActive OrElse TimerResolutionHelper.IsActive
                    Dim phaseText = If(isBoostStep,
                        If(String.IsNullOrEmpty(boostWarning), "Boosted (mit Session-Boost)", "Boosted (Session-Boost nicht verfügbar)"),
                        "Baseline (ohne Boost)")
                    SetStatus(String.Format(CultureInfo.InvariantCulture, "Benchmark {0}/4: {1} {2}/2 – CPU/RAM/GPU...", stepIdx + 1, phaseText, runIndex))
                    lblBenchmarkResult.Text = String.Format(CultureInfo.InvariantCulture, "Benchmark läuft: Durchgang {0}/4 ({1} {2}/2 – CPU/RAM/GPU)...", stepIdx + 1, stepLabel, runIndex)
                    Dim run = Await BenchmarkRunner.MeasureBlockAsync(stepLabel, includeGpu, boostActive, diag, overlays, token, runIndex, sessionGroupId)
                    If isBoostStep Then
                        run.PowerPlanChanged = boostPlanChanged
                    End If
                    If isBoostStep AndAlso Not String.IsNullOrEmpty(boostWarning) Then
                        run.ErrorMessage = If(String.IsNullOrEmpty(run.ErrorMessage), boostWarning, boostWarning & " | " & run.ErrorMessage)
                    End If
                    BenchmarkStore.AppendRun(run)
                    If isBoostStep Then
                        boostedRuns.Add(run)
                    Else
                        baselineRuns.Add(run)
                    End If
                Next

                Dim calibration = BenchmarkStore.LoadCalibration()
                Dim comparison = BenchmarkMath.BuildPairedComparison(baselineRuns, boostedRuns, calibration)
                PopulateBenchmarkListView(comparison)
                _lastBenchmarkReport = BenchmarkMath.BuildReportText(comparison)
                Dim compact = BenchmarkMath.FormatCompact(comparison)
                If Not String.IsNullOrEmpty(boostWarning) Then
                    Dim warnShort = If(boostWarning.Length > 58, boostWarning.Substring(0, 55) & "...", boostWarning)
                    compact &= Environment.NewLine & warnShort
                End If
                lblBenchmarkResult.Text = compact
                btnBenchmarkCopy.Enabled = True
                SetStatus(String.Format(CultureInfo.InvariantCulture, "Benchmark fertig (A/B/B/A, {0}): CPU {1:+0.0;-0.0;0.0}% | RAM {2:+0.0;-0.0;0.0}% | FPS {3:+0.0;-0.0;0.0}% | P99 {4:+0.0;-0.0;0.0}%",
                    comparison.NoiseStatusText, comparison.CpuDeltaPct, comparison.MemoryDeltaPct, comparison.FpsDeltaPct, comparison.P99DeltaPct))
            Catch ex As OperationCanceledException
                canceled = True
            Catch ex As Exception
                If token.IsCancellationRequested Then
                    canceled = True
                Else
                    lblBenchmarkResult.Text = "Benchmark-Fehler: " & ex.Message
                    SetStatus("Benchmark-Fehler: " & ex.Message)
                End If
            End Try

            If canceled Then
                lblBenchmarkResult.Text = "Benchmark abgebrochen (Session wird wiederhergestellt)."
                SetStatus("Benchmark abgebrochen.")
            End If

            ' 4. Session-Boost zwingend zurücknehmen (auch bei Abbruch/Fehler)
            Try
                If _booster.IsSessionActive OrElse _booster.HasPendingSessionFile() Then
                    Dim rest = Await Task.Run(Function() _booster.RestoreSession())
                    If Not rest.Success Then SetStatus("Benchmark: Session-Restore fehlgeschlagen: " & rest.Message)
                End If
            Catch ex As Exception
                SetStatus("Benchmark: Session-Restore Fehler: " & ex.Message)
            End Try
            Dim timerMsg As String = ""
            TimerResolutionHelper.TryDeactivate(timerMsg)

            _autoSessionOwned = False
            _noGameSince = Nothing
            _benchmarkBusy = False
            If _benchmarkCts IsNot Nothing Then
                Try
                    _benchmarkCts.Dispose()
                Catch
                End Try
                _benchmarkCts = Nothing
            End If
            btnBenchmarkCancel.Enabled = False
            SetInputsEnabled(True)
            btnBenchmark.Enabled = True
            btnBenchmarkCalibrate.Enabled = True
            chkBenchmarkGpu.Enabled = True
            UpdateSessionUi()
            UpdateButtonStates()
        End Sub

        Private Sub btnBenchmarkCancel_Click(sender As Object, e As EventArgs)
            If _benchmarkCts IsNot Nothing AndAlso Not _benchmarkCts.IsCancellationRequested Then
                _benchmarkCts.Cancel()
                btnBenchmarkCancel.Enabled = False
                SetStatus("Benchmark wird abgebrochen...")
            End If
        End Sub

        Private Sub btnBenchmarkCopy_Click(sender As Object, e As EventArgs)
            If String.IsNullOrEmpty(_lastBenchmarkReport) Then Return
            Try
                Clipboard.SetText(_lastBenchmarkReport)
                btnBenchmarkCopy.Text = "Kopiert"
                SetStatus("Benchmark-Report in die Zwischenablage kopiert.")
            Catch ex As Exception
                MessageBox.Show("Kopieren fehlgeschlagen: " & ex.Message, "Benchmark", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End Try
        End Sub

        Private Sub btnBenchmarkCalibrate_Click(sender As Object, e As EventArgs)
            If _benchmarkBusy OrElse _scanInProgress OrElse _quickBoostBusy Then Return
            Using dlg As New CalibrationDialog()
                If dlg.ShowDialog(Me) <> DialogResult.OK Then Return
                Dim entry As New CalibrationEntry With {
                    .Timestamp = DateTime.Now.ToString("o", CultureInfo.InvariantCulture),
                    .Label = "Lokale Referenz",
                    .SourceName = dlg.SourceName,
                    .BaselineFps = dlg.BaselineFps,
                    .BoostedFps = dlg.BoostedFps,
                    .Notes = dlg.Notes
                }
                If BenchmarkStore.AppendCalibration(entry) Then
                    Dim deltaPct = ((entry.BoostedFps - entry.BaselineFps) / entry.BaselineFps) * 100.0
                    SetStatus(String.Format(CultureInfo.InvariantCulture, "Lokale Kalibrierung gespeichert: {0} ({1:F1} -> {2:F1} FPS, {3:+0.0;-0.0;0.0}%).", entry.SourceName, entry.BaselineFps, entry.BoostedFps, deltaPct))
                Else
                    MessageBox.Show("Kalibrierung konnte nicht in benchmarks.json gespeichert werden.", "Lokale Kalibrierung", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                End If
            End Using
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

        Private Sub OnDrawSubItemBenchmark(sender As Object, e As DrawListViewSubItemEventArgs)
            UiThemeHelper.DrawListViewSubItem(sender, e)
        End Sub

    End Class

    ''' <summary>
    ''' Schlanker modaler Dark-Theme-Dialog für das lokale Kalibrierungs-Referenzpaar.
    ''' </summary>
    Friend Class CalibrationDialog
        Inherits Form

        Public Property SourceName As String = ""
        Public Property BaselineFps As Double
        Public Property BoostedFps As Double
        Public Property Notes As String = ""

        Private ReadOnly _lblError As Label
        Private ReadOnly _txtName As TextBox
        Private ReadOnly _txtBaseline As TextBox
        Private ReadOnly _txtBoost As TextBox
        Private ReadOnly _txtNotes As TextBox
        Private ReadOnly _btnOk As Button
        Private ReadOnly _btnCancel As Button

        Public Sub New()
            Me.Text = "Lokale Kalibrierung"
            Me.FormBorderStyle = FormBorderStyle.FixedDialog
            Me.ClientSize = New Size(560, 420)
            Me.StartPosition = FormStartPosition.CenterParent
            Me.ShowInTaskbar = False
            Me.ShowIcon = False
            Me.MaximizeBox = False
            Me.MinimizeBox = False
            Me.KeyPreview = True
            UiThemeHelper.ApplyTheme(Me)

            Dim lblTitle As New Label With {
                .Name = "lblCalibTitle",
                .Text = "Lokale Kalibrierung",
                .Location = New Point(20, 14),
                .AutoSize = True,
                .Font = UiThemeHelper.FontHeader
            }
            UiThemeHelper.StyleLabelPrimary(lblTitle)
            lblTitle.Font = UiThemeHelper.FontHeader

            Dim lblSubtitle As New Label With {
                .Name = "lblCalibSubtitle",
                .Text = "Eigenes Referenzpaar aus Spiel-Log: FPS ohne Boost und mit Session-Boost. Keine Schätzung – nur dokumentierte Messwerte.",
                .Location = New Point(20, 44),
                .Size = New Size(520, 34),
                .AutoSize = False
            }
            UiThemeHelper.StyleLabelSecondary(lblSubtitle)

            Dim lblName As New Label With {
                .Name = "lblCalibName",
                .Text = "Name / Quelle *",
                .Location = New Point(20, 86),
                .AutoSize = True
            }
            UiThemeHelper.StyleLabelSecondary(lblName)
            _txtName = New TextBox With {
                .Name = "txtCalibName",
                .Location = New Point(20, 106),
                .Size = New Size(520, 28),
                .MaxLength = 120,
                .TabIndex = 0
            }
            UiThemeHelper.StyleTextBox(_txtName)
            _txtName.Text = "Eigenes Spiel-Log"

            Dim lblBaseline As New Label With {
                .Name = "lblCalibBaseline",
                .Text = "Baseline-Referenz (FPS ohne Boost) *",
                .Location = New Point(20, 144),
                .AutoSize = True
            }
            UiThemeHelper.StyleLabelSecondary(lblBaseline)
            _txtBaseline = New TextBox With {
                .Name = "txtCalibBaseline",
                .Location = New Point(20, 164),
                .Size = New Size(250, 28),
                .MaxLength = 24,
                .TabIndex = 1
            }
            UiThemeHelper.StyleTextBox(_txtBaseline)

            Dim lblBoost As New Label With {
                .Name = "lblCalibBoost",
                .Text = "Boost-Referenz (FPS mit Boost) *",
                .Location = New Point(290, 144),
                .AutoSize = True
            }
            UiThemeHelper.StyleLabelSecondary(lblBoost)
            _txtBoost = New TextBox With {
                .Name = "txtCalibBoost",
                .Location = New Point(290, 164),
                .Size = New Size(250, 28),
                .MaxLength = 24,
                .TabIndex = 2
            }
            UiThemeHelper.StyleTextBox(_txtBoost)

            Dim lblNotes As New Label With {
                .Name = "lblCalibNotes",
                .Text = "Optionales Spiel/Log-Notizfeld",
                .Location = New Point(20, 202),
                .AutoSize = True
            }
            UiThemeHelper.StyleLabelSecondary(lblNotes)
            _txtNotes = New TextBox With {
                .Name = "txtCalibNotes",
                .Location = New Point(20, 222),
                .Size = New Size(520, 74),
                .Multiline = True,
                .AcceptsReturn = True,
                .ScrollBars = ScrollBars.Vertical,
                .MaxLength = 500,
                .TabIndex = 3
            }
            UiThemeHelper.StyleTextBox(_txtNotes)

            _lblError = New Label With {
                .Name = "lblCalibError",
                .Text = "",
                .Location = New Point(20, 304),
                .Size = New Size(520, 42),
                .AutoSize = False
            }
            UiThemeHelper.StyleLabelError(_lblError)

            _btnCancel = New Button With {
                .Name = "btnCalibCancel",
                .Text = "Abbrechen",
                .Location = New Point(322, 362),
                .Size = New Size(104, 38),
                .DialogResult = DialogResult.Cancel,
                .TabIndex = 4
            }
            UiThemeHelper.StyleRoundedButton(_btnCancel,
                Color.FromArgb(82, 82, 91),
                Color.FromArgb(63, 63, 70),
                Color.FromArgb(39, 39, 42))
            _btnCancel.Size = New Size(104, 38)

            _btnOk = New Button With {
                .Name = "btnCalibOk",
                .Text = "Speichern",
                .Location = New Point(436, 362),
                .Size = New Size(104, 38),
                .TabIndex = 5
            }
            UiThemeHelper.StyleRoundedButton(_btnOk,
                UiThemeHelper.ColorAccentScan,
                UiThemeHelper.ColorAccentScanHover,
                UiThemeHelper.ColorAccentScanPressed)
            _btnOk.Size = New Size(104, 38)

            Me.Controls.Add(lblTitle)
            Me.Controls.Add(lblSubtitle)
            Me.Controls.Add(lblName)
            Me.Controls.Add(_txtName)
            Me.Controls.Add(lblBaseline)
            Me.Controls.Add(_txtBaseline)
            Me.Controls.Add(lblBoost)
            Me.Controls.Add(_txtBoost)
            Me.Controls.Add(lblNotes)
            Me.Controls.Add(_txtNotes)
            Me.Controls.Add(_lblError)
            Me.Controls.Add(_btnCancel)
            Me.Controls.Add(_btnOk)

            Me.AcceptButton = _btnOk
            Me.CancelButton = _btnCancel
            AddHandler _btnOk.Click, AddressOf BtnOk_Click
            AddHandler _btnCancel.Click, AddressOf BtnCancel_Click
            AddHandler _txtName.TextChanged, AddressOf ClearError
            AddHandler _txtBaseline.TextChanged, AddressOf ClearError
            AddHandler _txtBoost.TextChanged, AddressOf ClearError
        End Sub

        Protected Overrides Sub OnShown(e As EventArgs)
            MyBase.OnShown(e)
            _txtName.Focus()
            _txtName.SelectAll()
        End Sub

        Private Sub ClearError(sender As Object, e As EventArgs)
            _lblError.Text = ""
        End Sub

        Private Sub BtnCancel_Click(sender As Object, e As EventArgs)
            Me.DialogResult = DialogResult.Cancel
            Me.Close()
        End Sub

        Private Sub BtnOk_Click(sender As Object, e As EventArgs)
            Dim name = _txtName.Text.Trim()
            If name.Length = 0 Then
                ShowError("Bitte Name / Quelle angeben.", _txtName)
                Return
            End If
            Dim baseFps As Double = 0.0
            Dim boostFps As Double = 0.0
            If Not TryParsePositiveDouble(_txtBaseline.Text, baseFps) Then
                ShowError("Baseline-Referenz: bitte positiven FPS-Wert eingeben (z. B. 100 oder 100,5).", _txtBaseline)
                Return
            End If
            If Not TryParsePositiveDouble(_txtBoost.Text, boostFps) Then
                ShowError("Boost-Referenz: bitte positiven FPS-Wert eingeben (z. B. 100 oder 100,5).", _txtBoost)
                Return
            End If
            SourceName = name
            BaselineFps = baseFps
            BoostedFps = boostFps
            Notes = _txtNotes.Text.Trim()
            Me.DialogResult = DialogResult.OK
            Me.Close()
        End Sub

        Private Sub ShowError(message As String, target As TextBox)
            _lblError.Text = message
            If target IsNot Nothing Then
                target.Focus()
                target.SelectAll()
            End If
        End Sub

        Friend Shared Function TryParsePositiveDouble(text As String, ByRef value As Double) As Boolean
            If String.IsNullOrWhiteSpace(text) Then Return False
            Dim trimmed = text.Trim()
            Dim parsed As Double
            Dim ok = Double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, parsed)
            If Not ok Then ok = Double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, parsed)
            If Not ok OrElse Double.IsNaN(parsed) OrElse Double.IsInfinity(parsed) OrElse parsed <= 0.0 Then Return False
            value = parsed
            Return True
        End Function
    End Class

End Namespace
