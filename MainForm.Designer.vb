Namespace VRAMCleanStarLite
    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Class MainForm
        Inherits System.Windows.Forms.Form

    Private components As System.ComponentModel.IContainer

    Protected Overrides Sub Dispose(disposing As Boolean)
        If disposing AndAlso components IsNot Nothing Then
            components.Dispose()
        End If
        MyBase.Dispose(disposing)
    End Sub

    Private Sub InitializeComponent()
        Me.components = New System.ComponentModel.Container()
        Me.splitContainer = New System.Windows.Forms.SplitContainer()
        Me.tlpClosable = New System.Windows.Forms.TableLayoutPanel()
        Me.lblClosableHeader = New System.Windows.Forms.Label()
        Me.lvClosable = New System.Windows.Forms.ListView()
        Me.chClosablePid = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chClosableName = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chClosableVRAM = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chClosableRAM = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chClosableCpu = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chClosableCategory = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chClosableWindow = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.tlpProtected = New System.Windows.Forms.TableLayoutPanel()
        Me.lblProtectedHeader = New System.Windows.Forms.Label()
        Me.lvProtected = New System.Windows.Forms.ListView()
        Me.chProtectedPid = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedName = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedVRAM = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedRAM = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedCpu = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedCategory = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedReason = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chProtectedWindow = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.tabMain = New DarkTabControl()
        Me.tabVram = New System.Windows.Forms.TabPage()
        Me.tabBenchmark = New System.Windows.Forms.TabPage()
        Me.panelBenchmarkTop = New System.Windows.Forms.Panel()
        Me.panelTop = New System.Windows.Forms.Panel()
        Me.lvBenchmarkDetails = New System.Windows.Forms.ListView()
        Me.chBenchmarkMetric = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chBenchmarkBaseline = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chBenchmarkBoosted = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chBenchmarkDelta = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.chBenchmarkStatus = CType(New System.Windows.Forms.ColumnHeader(), System.Windows.Forms.ColumnHeader)
        Me.lblMode = New System.Windows.Forms.Label()
        Me.cboScanMode = New System.Windows.Forms.ComboBox()
        Me.lblAdapters = New System.Windows.Forms.Label()
        Me.numMinMB = New System.Windows.Forms.NumericUpDown()
        Me.lblMinMB = New System.Windows.Forms.Label()
        Me.numMinRamMB = New System.Windows.Forms.NumericUpDown()
        Me.lblMinRamMB = New System.Windows.Forms.Label()
        Me.numMinCpuPercent = New System.Windows.Forms.NumericUpDown()
        Me.lblMinCpuPercent = New System.Windows.Forms.Label()
        Me.btnScan = New System.Windows.Forms.Button()
        Me.btnGameSession = New System.Windows.Forms.Button()
        Me.tlpBottom = New System.Windows.Forms.TableLayoutPanel()
        Me.pnlBadges = New System.Windows.Forms.FlowLayoutPanel()
        Me.lblBadgeClosable = New System.Windows.Forms.Label()
        Me.lblBadgeProtected = New System.Windows.Forms.Label()
        Me.lblStatus = New System.Windows.Forms.Label()
        Me.tlpButtons = New System.Windows.Forms.TableLayoutPanel()
        Me.btnCloseSelected = New System.Windows.Forms.Button()
        Me.btnCloseAll = New System.Windows.Forms.Button()
        Me.tabMain.SuspendLayout()
        Me.tabVram.SuspendLayout()
        Me.tabBenchmark.SuspendLayout()
        Me.panelBenchmarkTop.SuspendLayout()
        CType(Me.splitContainer, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.splitContainer.Panel1.SuspendLayout()
        Me.splitContainer.Panel2.SuspendLayout()
        Me.splitContainer.SuspendLayout()
        Me.tlpClosable.SuspendLayout()
        Me.tlpProtected.SuspendLayout()
        CType(Me.numMinMB, System.ComponentModel.ISupportInitialize).BeginInit()
        CType(Me.numMinRamMB, System.ComponentModel.ISupportInitialize).BeginInit()
        CType(Me.numMinCpuPercent, System.ComponentModel.ISupportInitialize).BeginInit()
        Me.panelTop.SuspendLayout()
        Me.tlpBottom.SuspendLayout()
        Me.pnlBadges.SuspendLayout()
        Me.tlpButtons.SuspendLayout()
        Me.SuspendLayout()
        '
        'splitContainer
        '
        Me.splitContainer.Dock = System.Windows.Forms.DockStyle.Fill
        Me.splitContainer.Location = New System.Drawing.Point(0, 252)
        Me.splitContainer.Name = "splitContainer"
        Me.splitContainer.Orientation = System.Windows.Forms.Orientation.Horizontal
        '
        'splitContainer.Panel1
        '
        Me.splitContainer.Panel1.Controls.Add(Me.tlpClosable)
        Me.splitContainer.Panel1MinSize = 150
        Me.splitContainer.Panel1.Padding = New System.Windows.Forms.Padding(0)
        '
        'splitContainer.Panel2
        '
        Me.splitContainer.Panel2.Controls.Add(Me.tlpProtected)
        Me.splitContainer.Panel2MinSize = 120
        Me.splitContainer.Panel2.Padding = New System.Windows.Forms.Padding(0)
        Me.splitContainer.Size = New System.Drawing.Size(1120, 300)
        Me.splitContainer.SplitterDistance = 176
        Me.splitContainer.SplitterWidth = 1
        Me.splitContainer.TabIndex = 0
        '
        'tlpClosable
        '
        Me.tlpClosable.ColumnCount = 1
        Me.tlpClosable.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpClosable.Controls.Add(Me.lblClosableHeader, 0, 0)
        Me.tlpClosable.Controls.Add(Me.lvClosable, 0, 1)
        Me.tlpClosable.Dock = System.Windows.Forms.DockStyle.Fill
        Me.tlpClosable.Location = New System.Drawing.Point(0, 0)
        Me.tlpClosable.Name = "tlpClosable"
        Me.tlpClosable.RowCount = 2
        Me.tlpClosable.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32.0!))
        Me.tlpClosable.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpClosable.Size = New System.Drawing.Size(1120, 220)
        Me.tlpClosable.TabIndex = 0
        '
        'lblClosableHeader
        '
        Me.lblClosableHeader.BackColor = System.Drawing.Color.FromArgb(CType(CType(32, Byte), Integer), CType(CType(32, Byte), Integer), CType(CType(36, Byte), Integer))
        Me.lblClosableHeader.Dock = System.Windows.Forms.DockStyle.Fill
        Me.lblClosableHeader.Font = New System.Drawing.Font("Segoe UI", 9.5!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.lblClosableHeader.ForeColor = System.Drawing.Color.FromArgb(CType(CType(244, Byte), Integer), CType(CType(244, Byte), Integer), CType(CType(245, Byte), Integer))
        Me.lblClosableHeader.Location = New System.Drawing.Point(0, 0)
        Me.lblClosableHeader.Margin = New System.Windows.Forms.Padding(0)
        Me.lblClosableHeader.Name = "lblClosableHeader"
        Me.lblClosableHeader.Padding = New System.Windows.Forms.Padding(12, 0, 12, 0)
        Me.lblClosableHeader.Size = New System.Drawing.Size(1120, 32)
        Me.lblClosableHeader.TabIndex = 0
        Me.lblClosableHeader.Text = "SCHLIEßBARE PROZESSE  (0)"
        Me.lblClosableHeader.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
        '
        'lvClosable
        '
        Me.lvClosable.CheckBoxes = True
        Me.lvClosable.Columns.AddRange(New System.Windows.Forms.ColumnHeader() {Me.chClosablePid, Me.chClosableName, Me.chClosableVRAM, Me.chClosableRAM, Me.chClosableCpu, Me.chClosableCategory, Me.chClosableWindow})
        Me.lvClosable.Dock = System.Windows.Forms.DockStyle.Fill
        Me.lvClosable.FullRowSelect = True
        Me.lvClosable.GridLines = False
        Me.lvClosable.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable
        Me.lvClosable.HideSelection = False
        Me.lvClosable.Location = New System.Drawing.Point(0, 32)
        Me.lvClosable.Margin = New System.Windows.Forms.Padding(0)
        Me.lvClosable.Name = "lvClosable"
        Me.lvClosable.OwnerDraw = True
        Me.lvClosable.Size = New System.Drawing.Size(1120, 188)
        Me.lvClosable.TabIndex = 1
        Me.lvClosable.UseCompatibleStateImageBehavior = False
        Me.lvClosable.View = System.Windows.Forms.View.Details
        '
        'chClosablePid
        '
        Me.chClosablePid.Text = ""
        Me.chClosablePid.Width = 44
        '
        'chClosableName
        '
        Me.chClosableName.Text = "Prozess"
        Me.chClosableName.Width = 200
        '
        'chClosableVRAM
        '
        Me.chClosableVRAM.Text = "VRAM (MB)"
        Me.chClosableVRAM.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chClosableVRAM.Width = 95
        '
        'chClosableRAM
        '
        Me.chClosableRAM.Text = "RAM (MB)"
        Me.chClosableRAM.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chClosableRAM.Width = 95
        '
        'chClosableCpu
        '
        Me.chClosableCpu.Text = "CPU (%)"
        Me.chClosableCpu.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chClosableCpu.Width = 75
        '
        'chClosableCategory
        '
        Me.chClosableCategory.Text = "Typ/Kategorie"
        Me.chClosableCategory.Width = 105
        '
        'chClosableWindow
        '
        Me.chClosableWindow.Text = "Fenstertitel"
        Me.chClosableWindow.Width = 400
        '
        'tlpProtected
        '
        Me.tlpProtected.ColumnCount = 1
        Me.tlpProtected.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpProtected.Controls.Add(Me.lblProtectedHeader, 0, 0)
        Me.tlpProtected.Controls.Add(Me.lvProtected, 0, 1)
        Me.tlpProtected.Dock = System.Windows.Forms.DockStyle.Fill
        Me.tlpProtected.Location = New System.Drawing.Point(0, 0)
        Me.tlpProtected.Name = "tlpProtected"
        Me.tlpProtected.RowCount = 2
        Me.tlpProtected.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 32.0!))
        Me.tlpProtected.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpProtected.Size = New System.Drawing.Size(1120, 187)
        Me.tlpProtected.TabIndex = 0
        '
        'lblProtectedHeader
        '
        Me.lblProtectedHeader.BackColor = System.Drawing.Color.FromArgb(CType(CType(32, Byte), Integer), CType(CType(32, Byte), Integer), CType(CType(36, Byte), Integer))
        Me.lblProtectedHeader.Dock = System.Windows.Forms.DockStyle.Fill
        Me.lblProtectedHeader.Font = New System.Drawing.Font("Segoe UI", 9.5!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.lblProtectedHeader.ForeColor = System.Drawing.Color.FromArgb(CType(CType(244, Byte), Integer), CType(CType(244, Byte), Integer), CType(CType(245, Byte), Integer))
        Me.lblProtectedHeader.Location = New System.Drawing.Point(0, 0)
        Me.lblProtectedHeader.Margin = New System.Windows.Forms.Padding(0)
        Me.lblProtectedHeader.Name = "lblProtectedHeader"
        Me.lblProtectedHeader.Padding = New System.Windows.Forms.Padding(12, 0, 12, 0)
        Me.lblProtectedHeader.Size = New System.Drawing.Size(1120, 32)
        Me.lblProtectedHeader.TabIndex = 0
        Me.lblProtectedHeader.Text = "GESCHÜTZTE PROZESSE  (0)"
        Me.lblProtectedHeader.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
        '
        'lvProtected
        '
        Me.lvProtected.CheckBoxes = False
        Me.lvProtected.Columns.AddRange(New System.Windows.Forms.ColumnHeader() {Me.chProtectedPid, Me.chProtectedName, Me.chProtectedVRAM, Me.chProtectedRAM, Me.chProtectedCpu, Me.chProtectedCategory, Me.chProtectedReason, Me.chProtectedWindow})
        Me.lvProtected.Dock = System.Windows.Forms.DockStyle.Fill
        Me.lvProtected.FullRowSelect = True
        Me.lvProtected.GridLines = False
        Me.lvProtected.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable
        Me.lvProtected.HideSelection = False
        Me.lvProtected.Location = New System.Drawing.Point(0, 32)
        Me.lvProtected.Margin = New System.Windows.Forms.Padding(0)
        Me.lvProtected.Name = "lvProtected"
        Me.lvProtected.OwnerDraw = True
        Me.lvProtected.Size = New System.Drawing.Size(1120, 155)
        Me.lvProtected.TabIndex = 1
        Me.lvProtected.UseCompatibleStateImageBehavior = False
        Me.lvProtected.View = System.Windows.Forms.View.Details
        '
        'chProtectedPid
        '
        Me.chProtectedPid.Text = "PID"
        Me.chProtectedPid.Width = 60
        '
        'chProtectedName
        '
        Me.chProtectedName.Text = "Prozess"
        Me.chProtectedName.Width = 180
        '
        'chProtectedVRAM
        '
        Me.chProtectedVRAM.Text = "VRAM (MB)"
        Me.chProtectedVRAM.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chProtectedVRAM.Width = 90
        '
        'chProtectedRAM
        '
        Me.chProtectedRAM.Text = "RAM (MB)"
        Me.chProtectedRAM.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chProtectedRAM.Width = 90
        '
        'chProtectedCpu
        '
        Me.chProtectedCpu.Text = "CPU (%)"
        Me.chProtectedCpu.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chProtectedCpu.Width = 70
        '
        'chProtectedCategory
        '
        Me.chProtectedCategory.Text = "Typ/Kategorie"
        Me.chProtectedCategory.Width = 100
        '
        'chProtectedReason
        '
        Me.chProtectedReason.Text = "Grund"
        Me.chProtectedReason.Width = 170
        '
        'chProtectedWindow
        '
        Me.chProtectedWindow.Text = "Fenstertitel"
        Me.chProtectedWindow.Width = 300
        '
        'panelTop
        '
        Me.panelTop.Controls.Add(Me.lblAdapters)
        Me.panelTop.Controls.Add(Me.numMinCpuPercent)
        Me.panelTop.Controls.Add(Me.lblMinCpuPercent)
        Me.panelTop.Controls.Add(Me.numMinRamMB)
        Me.panelTop.Controls.Add(Me.lblMinRamMB)
        Me.panelTop.Controls.Add(Me.numMinMB)
        Me.panelTop.Controls.Add(Me.lblMinMB)
        Me.panelTop.Controls.Add(Me.cboScanMode)
        Me.panelTop.Controls.Add(Me.lblMode)
        Me.panelTop.Controls.Add(Me.btnGameSession)
        Me.panelTop.Controls.Add(Me.btnScan)
        Me.panelTop.Dock = System.Windows.Forms.DockStyle.Top
        Me.panelTop.Location = New System.Drawing.Point(0, 0)
        Me.panelTop.Name = "panelTop"
        Me.panelTop.Padding = New System.Windows.Forms.Padding(16, 12, 16, 12)
        Me.panelTop.Size = New System.Drawing.Size(1120, 252)
        Me.panelTop.TabIndex = 1
        '
        'lblMode
        '
        Me.lblMode.AutoSize = True
        Me.lblMode.Location = New System.Drawing.Point(16, 18)
        Me.lblMode.Name = "lblMode"
        Me.lblMode.Size = New System.Drawing.Size(45, 15)
        Me.lblMode.TabIndex = 6
        Me.lblMode.Text = "Modus:"
        '
        'cboScanMode
        '
        Me.cboScanMode.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList
        Me.cboScanMode.FormattingEnabled = True
        Me.cboScanMode.Items.AddRange(New Object() {"VRAM nur", "Game Booster (CPU + VRAM)", "Nur Hintergrund (RAM)"})
        Me.cboScanMode.Location = New System.Drawing.Point(64, 14)
        Me.cboScanMode.Name = "cboScanMode"
        Me.cboScanMode.Size = New System.Drawing.Size(205, 23)
        Me.cboScanMode.TabIndex = 5
        '
        'lblAdapters
        '
        Me.lblAdapters.AutoEllipsis = True
        Me.lblAdapters.AutoSize = False
        Me.lblAdapters.Location = New System.Drawing.Point(16, 61)
        Me.lblAdapters.Name = "lblAdapters"
        Me.lblAdapters.Size = New System.Drawing.Size(830, 20)
        Me.lblAdapters.TabIndex = 3
        Me.lblAdapters.Text = "GPU-Adapter: -"
        '
        'numMinMB
        '
        Me.numMinMB.Increment = New Decimal(New Integer() {10, 0, 0, 0})
        Me.numMinMB.Location = New System.Drawing.Point(378, 14)
        Me.numMinMB.Maximum = New Decimal(New Integer() {10000, 0, 0, 0})
        Me.numMinMB.Minimum = New Decimal(New Integer() {1, 0, 0, 0})
        Me.numMinMB.Name = "numMinMB"
        Me.numMinMB.Size = New System.Drawing.Size(68, 23)
        Me.numMinMB.TabIndex = 1
            Me.numMinMB.Value = New Decimal(New Integer() {20, 0, 0, 0})
            '
            'lblMinMB
            '
            Me.lblMinMB.AutoSize = True
        Me.lblMinMB.Location = New System.Drawing.Point(279, 18)
        Me.lblMinMB.Name = "lblMinMB"
        Me.lblMinMB.Size = New System.Drawing.Size(92, 15)
        Me.lblMinMB.TabIndex = 2
        Me.lblMinMB.Text = "Min. VRAM (MB):"
        '
        'numMinRamMB
        '
        Me.numMinRamMB.Increment = New Decimal(New Integer() {10, 0, 0, 0})
        Me.numMinRamMB.Location = New System.Drawing.Point(548, 14)
        Me.numMinRamMB.Maximum = New Decimal(New Integer() {10000, 0, 0, 0})
        Me.numMinRamMB.Minimum = New Decimal(New Integer() {1, 0, 0, 0})
        Me.numMinRamMB.Name = "numMinRamMB"
        Me.numMinRamMB.Size = New System.Drawing.Size(68, 23)
        Me.numMinRamMB.TabIndex = 4
        Me.numMinRamMB.Value = New Decimal(New Integer() {100, 0, 0, 0})
        '
        'lblMinRamMB
        '
        Me.lblMinRamMB.AutoSize = True
        Me.lblMinRamMB.Location = New System.Drawing.Point(449, 18)
        Me.lblMinRamMB.Name = "lblMinRamMB"
        Me.lblMinRamMB.Size = New System.Drawing.Size(91, 15)
        Me.lblMinRamMB.TabIndex = 7
        Me.lblMinRamMB.Text = "Min. RAM (MB):"
        '
        'numMinCpuPercent
        '
        Me.numMinCpuPercent.DecimalPlaces = 1
        Me.numMinCpuPercent.Increment = New Decimal(New Integer() {5, 0, 0, 65536})
        Me.numMinCpuPercent.Location = New System.Drawing.Point(721, 14)
        Me.numMinCpuPercent.Maximum = New Decimal(New Integer() {100, 0, 0, 0})
        Me.numMinCpuPercent.Name = "numMinCpuPercent"
        Me.numMinCpuPercent.Size = New System.Drawing.Size(62, 23)
        Me.numMinCpuPercent.TabIndex = 9
        Me.numMinCpuPercent.Value = New Decimal(New Integer() {3, 0, 0, 0})
        '
        'lblMinCpuPercent
        '
        Me.lblMinCpuPercent.AutoSize = True
        Me.lblMinCpuPercent.Location = New System.Drawing.Point(626, 18)
        Me.lblMinCpuPercent.Name = "lblMinCpuPercent"
        Me.lblMinCpuPercent.Size = New System.Drawing.Size(86, 15)
        Me.lblMinCpuPercent.TabIndex = 8
        Me.lblMinCpuPercent.Text = "Min. CPU (%):"
        '
        'btnGameSession
        '
        Me.btnGameSession.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnGameSession.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.btnGameSession.Location = New System.Drawing.Point(864, 50)
        Me.btnGameSession.Name = "btnGameSession"
        Me.btnGameSession.Size = New System.Drawing.Size(240, 36)
        Me.btnGameSession.TabIndex = 10
        Me.btnGameSession.Text = "Game-Session: Start"
        Me.btnGameSession.UseVisualStyleBackColor = True
        '
        'btnScan
        '
        Me.btnScan.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnScan.Font = New System.Drawing.Font("Segoe UI", 9.5!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.btnScan.Location = New System.Drawing.Point(1016, 10)
        Me.btnScan.Name = "btnScan"
        Me.btnScan.Size = New System.Drawing.Size(88, 36)
        Me.btnScan.TabIndex = 0
        Me.btnScan.Text = "SCAN"
        Me.btnScan.UseVisualStyleBackColor = True
        '
        'tlpBottom
        '
        Me.tlpBottom.ColumnCount = 2
        Me.tlpBottom.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpBottom.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 280.0!))
        Me.tlpBottom.Controls.Add(Me.pnlBadges, 0, 0)
        Me.tlpBottom.Controls.Add(Me.lblStatus, 0, 1)
        Me.tlpBottom.Controls.Add(Me.tlpButtons, 1, 0)
        Me.tlpBottom.Dock = System.Windows.Forms.DockStyle.Bottom
        Me.tlpBottom.Location = New System.Drawing.Point(0, 566)
        Me.tlpBottom.Name = "tlpBottom"
        Me.tlpBottom.Padding = New System.Windows.Forms.Padding(16, 8, 16, 8)
        Me.tlpBottom.RowCount = 2
        Me.tlpBottom.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 44.0!))
        Me.tlpBottom.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpBottom.Size = New System.Drawing.Size(1120, 88)
        Me.tlpBottom.TabIndex = 2
        Me.tlpBottom.SetColumnSpan(Me.lblStatus, 2)
        '
        'pnlBadges
        '
        Me.pnlBadges.AutoSize = False
        Me.pnlBadges.Controls.Add(Me.lblBadgeClosable)
        Me.pnlBadges.Controls.Add(Me.lblBadgeProtected)
        Me.pnlBadges.Dock = System.Windows.Forms.DockStyle.Fill
        Me.pnlBadges.FlowDirection = System.Windows.Forms.FlowDirection.LeftToRight
        Me.pnlBadges.Location = New System.Drawing.Point(16, 8)
        Me.pnlBadges.Margin = New System.Windows.Forms.Padding(0)
        Me.pnlBadges.Name = "pnlBadges"
        Me.pnlBadges.Padding = New System.Windows.Forms.Padding(0, 4, 0, 0)
        Me.pnlBadges.Size = New System.Drawing.Size(808, 44)
        Me.pnlBadges.TabIndex = 0
        Me.pnlBadges.WrapContents = False
        '
        'lblBadgeClosable
        '
        Me.lblBadgeClosable.AutoSize = True
        Me.lblBadgeClosable.BackColor = System.Drawing.Color.FromArgb(CType(CType(32, Byte), Integer), CType(CType(32, Byte), Integer), CType(CType(36, Byte), Integer))
        Me.lblBadgeClosable.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.lblBadgeClosable.ForeColor = System.Drawing.Color.FromArgb(CType(CType(59, Byte), Integer), CType(CType(130, Byte), Integer), CType(CType(246, Byte), Integer))
        Me.lblBadgeClosable.Location = New System.Drawing.Point(0, 4)
        Me.lblBadgeClosable.Margin = New System.Windows.Forms.Padding(0, 0, 8, 0)
        Me.lblBadgeClosable.MinimumSize = New System.Drawing.Size(160, 32)
        Me.lblBadgeClosable.Name = "lblBadgeClosable"
        Me.lblBadgeClosable.Padding = New System.Windows.Forms.Padding(12, 0, 12, 0)
        Me.lblBadgeClosable.Size = New System.Drawing.Size(160, 32)
        Me.lblBadgeClosable.TabIndex = 0
        Me.lblBadgeClosable.Text = "Schließbar: 0 MB VRAM / 0 MB RAM / 0.0% CPU (0)"
        Me.lblBadgeClosable.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
        '
        'lblBadgeProtected
        '
        Me.lblBadgeProtected.AutoSize = True
        Me.lblBadgeProtected.BackColor = System.Drawing.Color.FromArgb(CType(CType(32, Byte), Integer), CType(CType(32, Byte), Integer), CType(CType(36, Byte), Integer))
        Me.lblBadgeProtected.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.lblBadgeProtected.ForeColor = System.Drawing.Color.FromArgb(CType(CType(245, Byte), Integer), CType(CType(158, Byte), Integer), CType(CType(11, Byte), Integer))
        Me.lblBadgeProtected.Location = New System.Drawing.Point(168, 4)
        Me.lblBadgeProtected.Margin = New System.Windows.Forms.Padding(0, 0, 8, 0)
        Me.lblBadgeProtected.MinimumSize = New System.Drawing.Size(160, 32)
        Me.lblBadgeProtected.Name = "lblBadgeProtected"
        Me.lblBadgeProtected.Padding = New System.Windows.Forms.Padding(12, 0, 12, 0)
        Me.lblBadgeProtected.Size = New System.Drawing.Size(160, 32)
        Me.lblBadgeProtected.TabIndex = 1
        Me.lblBadgeProtected.Text = "Geschützt: 0 MB VRAM / 0 MB RAM / 0.0% CPU (0)"
        Me.lblBadgeProtected.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
        '
        'lblStatus
        '
        Me.lblStatus.AutoEllipsis = True
        Me.lblStatus.Dock = System.Windows.Forms.DockStyle.Fill
        Me.lblStatus.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.lblStatus.ForeColor = System.Drawing.Color.FromArgb(CType(CType(113, Byte), Integer), CType(CType(113, Byte), Integer), CType(CType(122, Byte), Integer))
        Me.lblStatus.Location = New System.Drawing.Point(16, 52)
        Me.lblStatus.Margin = New System.Windows.Forms.Padding(0, 4, 0, 0)
        Me.lblStatus.Name = "lblStatus"
        Me.lblStatus.Size = New System.Drawing.Size(1088, 28)
        Me.lblStatus.TabIndex = 1
        Me.lblStatus.Text = "Bereit. Klicken Sie SCAN."
        Me.lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
        '
        'tlpButtons
        '
        Me.tlpButtons.ColumnCount = 2
        Me.tlpButtons.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50.0!))
        Me.tlpButtons.ColumnStyles.Add(New System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50.0!))
        Me.tlpButtons.Controls.Add(Me.btnCloseSelected, 0, 0)
        Me.tlpButtons.Controls.Add(Me.btnCloseAll, 1, 0)
        Me.tlpButtons.Dock = System.Windows.Forms.DockStyle.Fill
        Me.tlpButtons.Location = New System.Drawing.Point(828, 8)
        Me.tlpButtons.Margin = New System.Windows.Forms.Padding(4, 0, 0, 0)
        Me.tlpButtons.Name = "tlpButtons"
        Me.tlpButtons.RowCount = 1
        Me.tlpButtons.RowStyles.Add(New System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100.0!))
        Me.tlpButtons.Size = New System.Drawing.Size(276, 44)
        Me.tlpButtons.TabIndex = 2
        '
        'btnCloseSelected
        '
        Me.btnCloseSelected.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnCloseSelected.Enabled = False
        Me.btnCloseSelected.Font = New System.Drawing.Font("Segoe UI", 9.5!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.btnCloseSelected.Location = New System.Drawing.Point(3, 3)
        Me.btnCloseSelected.Margin = New System.Windows.Forms.Padding(3, 3, 4, 3)
        Me.btnCloseSelected.MinimumSize = New System.Drawing.Size(120, 36)
        Me.btnCloseSelected.Name = "btnCloseSelected"
        Me.btnCloseSelected.Size = New System.Drawing.Size(130, 43)
        Me.btnCloseSelected.TabIndex = 0
        Me.btnCloseSelected.Text = "AUSGEWÄHLTE"
        Me.btnCloseSelected.UseVisualStyleBackColor = True
        '
        'btnCloseAll
        '
        Me.btnCloseAll.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
        Me.btnCloseAll.Enabled = False
        Me.btnCloseAll.Font = New System.Drawing.Font("Segoe UI", 9.5!, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.btnCloseAll.Location = New System.Drawing.Point(140, 3)
        Me.btnCloseAll.Margin = New System.Windows.Forms.Padding(4, 3, 3, 3)
        Me.btnCloseAll.MinimumSize = New System.Drawing.Size(120, 36)
        Me.btnCloseAll.Name = "btnCloseAll"
        Me.btnCloseAll.Size = New System.Drawing.Size(129, 43)
        Me.btnCloseAll.TabIndex = 1
        Me.btnCloseAll.Text = "ALLES SCHLIESSEN"
        Me.btnCloseAll.UseVisualStyleBackColor = True
        '
        'tabMain
        '
        Me.tabMain.Controls.Add(Me.tabVram)
        Me.tabMain.Controls.Add(Me.tabBenchmark)
        Me.tabMain.Dock = System.Windows.Forms.DockStyle.Fill
        Me.tabMain.DrawMode = System.Windows.Forms.TabDrawMode.OwnerDrawFixed
        Me.tabMain.ItemSize = New System.Drawing.Size(180, 32)
        Me.tabMain.Location = New System.Drawing.Point(0, 0)
        Me.tabMain.Name = "tabMain"
        Me.tabMain.SelectedIndex = 0
        Me.tabMain.Size = New System.Drawing.Size(1120, 680)
        Me.tabMain.SizeMode = System.Windows.Forms.TabSizeMode.Fixed
        Me.tabMain.TabIndex = 0
        '
        'tabVram
        '
        Me.tabVram.BackColor = System.Drawing.Color.FromArgb(CType(CType(24, Byte), Integer), CType(CType(24, Byte), Integer), CType(CType(27, Byte), Integer))
        Me.tabVram.Controls.Add(Me.splitContainer)
        Me.tabVram.Controls.Add(Me.tlpBottom)
        Me.tabVram.Controls.Add(Me.panelTop)
        Me.tabVram.Location = New System.Drawing.Point(4, 36)
        Me.tabVram.Name = "tabVram"
        Me.tabVram.Padding = New System.Windows.Forms.Padding(0)
        Me.tabVram.Size = New System.Drawing.Size(1112, 640)
        Me.tabVram.TabIndex = 0
        Me.tabVram.Text = "VRAM / Prozesse"
        '
        'tabBenchmark
        '
        Me.tabBenchmark.BackColor = System.Drawing.Color.FromArgb(CType(CType(24, Byte), Integer), CType(CType(24, Byte), Integer), CType(CType(27, Byte), Integer))
        Me.tabBenchmark.Controls.Add(Me.lvBenchmarkDetails)
        Me.tabBenchmark.Controls.Add(Me.panelBenchmarkTop)
        Me.tabBenchmark.Location = New System.Drawing.Point(4, 36)
        Me.tabBenchmark.Name = "tabBenchmark"
        Me.tabBenchmark.Padding = New System.Windows.Forms.Padding(16, 10, 16, 14)
        Me.tabBenchmark.Size = New System.Drawing.Size(1112, 640)
        Me.tabBenchmark.TabIndex = 1
        Me.tabBenchmark.Text = "Benchmark"
        '
        'panelBenchmarkTop
        '
        Me.panelBenchmarkTop.BackColor = System.Drawing.Color.FromArgb(CType(CType(24, Byte), Integer), CType(CType(24, Byte), Integer), CType(CType(27, Byte), Integer))
        Me.panelBenchmarkTop.Dock = System.Windows.Forms.DockStyle.Top
        Me.panelBenchmarkTop.Location = New System.Drawing.Point(16, 10)
        Me.panelBenchmarkTop.Name = "panelBenchmarkTop"
        Me.panelBenchmarkTop.Size = New System.Drawing.Size(1080, 156)
        Me.panelBenchmarkTop.TabIndex = 0
        '
        'lvBenchmarkDetails
        '
        Me.lvBenchmarkDetails.BackColor = System.Drawing.Color.FromArgb(CType(CType(32, Byte), Integer), CType(CType(32, Byte), Integer), CType(CType(36, Byte), Integer))
        Me.lvBenchmarkDetails.BorderStyle = System.Windows.Forms.BorderStyle.None
        Me.lvBenchmarkDetails.Columns.AddRange(New System.Windows.Forms.ColumnHeader() {Me.chBenchmarkMetric, Me.chBenchmarkBaseline, Me.chBenchmarkBoosted, Me.chBenchmarkDelta, Me.chBenchmarkStatus})
        Me.lvBenchmarkDetails.Dock = System.Windows.Forms.DockStyle.Fill
        Me.lvBenchmarkDetails.ForeColor = System.Drawing.Color.FromArgb(CType(CType(244, Byte), Integer), CType(CType(244, Byte), Integer), CType(CType(245, Byte), Integer))
        Me.lvBenchmarkDetails.FullRowSelect = True
        Me.lvBenchmarkDetails.GridLines = False
        Me.lvBenchmarkDetails.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable
        Me.lvBenchmarkDetails.HideSelection = False
        Me.lvBenchmarkDetails.Location = New System.Drawing.Point(16, 166)
        Me.lvBenchmarkDetails.MinimumSize = New System.Drawing.Size(400, 240)
        Me.lvBenchmarkDetails.MultiSelect = False
        Me.lvBenchmarkDetails.Name = "lvBenchmarkDetails"
        Me.lvBenchmarkDetails.OwnerDraw = True
        Me.lvBenchmarkDetails.Size = New System.Drawing.Size(1080, 460)
        Me.lvBenchmarkDetails.TabIndex = 1
        Me.lvBenchmarkDetails.UseCompatibleStateImageBehavior = False
        Me.lvBenchmarkDetails.View = System.Windows.Forms.View.Details
        '
        'chBenchmarkMetric
        '
        Me.chBenchmarkMetric.Text = "Metrik"
        Me.chBenchmarkMetric.Width = 170
        '
        'chBenchmarkBaseline
        '
        Me.chBenchmarkBaseline.Text = "Vorher/Baseline"
        Me.chBenchmarkBaseline.Width = 220
        '
        'chBenchmarkBoosted
        '
        Me.chBenchmarkBoosted.Text = "Nachher/Boosted"
        Me.chBenchmarkBoosted.Width = 220
        '
        'chBenchmarkDelta
        '
        Me.chBenchmarkDelta.Text = "Delta"
        Me.chBenchmarkDelta.TextAlign = System.Windows.Forms.HorizontalAlignment.Right
        Me.chBenchmarkDelta.Width = 150
        '
        'chBenchmarkStatus
        '
        Me.chBenchmarkStatus.Text = "Status/Plan"
        Me.chBenchmarkStatus.Width = 328
        '
        'MainForm
        '
        Me.AutoScaleDimensions = New System.Drawing.SizeF(7.0!, 15.0!)
        Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
        Me.ClientSize = New System.Drawing.Size(1120, 680)
        Me.Controls.Add(Me.tabMain)
        Me.Font = New System.Drawing.Font("Segoe UI", 9.0!, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, CType(0, Byte))
        Me.MinimumSize = New System.Drawing.Size(1000, 700)
        Me.Name = "MainForm"
        Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen
        Me.Text = "VRAM-CleanStar Lite+"
        Me.tabMain.ResumeLayout(False)
        Me.tabVram.ResumeLayout(False)
        Me.tabBenchmark.ResumeLayout(False)
        Me.panelBenchmarkTop.ResumeLayout(False)
        Me.splitContainer.Panel1.ResumeLayout(False)
        Me.splitContainer.Panel2.ResumeLayout(False)
        CType(Me.splitContainer, System.ComponentModel.ISupportInitialize).EndInit()
        Me.splitContainer.ResumeLayout(False)
        Me.tlpClosable.ResumeLayout(False)
        Me.tlpProtected.ResumeLayout(False)
        CType(Me.numMinMB, System.ComponentModel.ISupportInitialize).EndInit()
        CType(Me.numMinRamMB, System.ComponentModel.ISupportInitialize).EndInit()
        CType(Me.numMinCpuPercent, System.ComponentModel.ISupportInitialize).EndInit()
        Me.panelTop.ResumeLayout(False)
        Me.panelTop.PerformLayout()
        Me.tlpBottom.ResumeLayout(False)
        Me.tlpBottom.PerformLayout()
        Me.pnlBadges.ResumeLayout(False)
        Me.pnlBadges.PerformLayout()
        Me.tlpButtons.ResumeLayout(False)
        Me.ResumeLayout(False)

    End Sub

    Friend WithEvents tabMain As DarkTabControl
    Friend WithEvents tabVram As System.Windows.Forms.TabPage
    Friend WithEvents tabBenchmark As System.Windows.Forms.TabPage
    Friend WithEvents panelBenchmarkTop As System.Windows.Forms.Panel
    Friend WithEvents splitContainer As System.Windows.Forms.SplitContainer
    Friend WithEvents tlpClosable As System.Windows.Forms.TableLayoutPanel
    Friend WithEvents lblClosableHeader As System.Windows.Forms.Label
    Friend WithEvents lvClosable As System.Windows.Forms.ListView
    Friend WithEvents chClosablePid As System.Windows.Forms.ColumnHeader
    Friend WithEvents chClosableName As System.Windows.Forms.ColumnHeader
    Friend WithEvents chClosableVRAM As System.Windows.Forms.ColumnHeader
    Friend WithEvents chClosableRAM As System.Windows.Forms.ColumnHeader
    Friend WithEvents chClosableCpu As System.Windows.Forms.ColumnHeader
    Friend WithEvents chClosableCategory As System.Windows.Forms.ColumnHeader
    Friend WithEvents chClosableWindow As System.Windows.Forms.ColumnHeader
    Friend WithEvents tlpProtected As System.Windows.Forms.TableLayoutPanel
    Friend WithEvents lblProtectedHeader As System.Windows.Forms.Label
    Friend WithEvents lvProtected As System.Windows.Forms.ListView
    Friend WithEvents chProtectedPid As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedName As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedVRAM As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedRAM As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedCpu As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedCategory As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedReason As System.Windows.Forms.ColumnHeader
    Friend WithEvents chProtectedWindow As System.Windows.Forms.ColumnHeader
    Friend WithEvents panelTop As System.Windows.Forms.Panel
    Friend WithEvents lvBenchmarkDetails As System.Windows.Forms.ListView
    Friend WithEvents chBenchmarkMetric As System.Windows.Forms.ColumnHeader
    Friend WithEvents chBenchmarkBaseline As System.Windows.Forms.ColumnHeader
    Friend WithEvents chBenchmarkBoosted As System.Windows.Forms.ColumnHeader
    Friend WithEvents chBenchmarkDelta As System.Windows.Forms.ColumnHeader
    Friend WithEvents chBenchmarkStatus As System.Windows.Forms.ColumnHeader
    Friend WithEvents lblMode As System.Windows.Forms.Label
    Friend WithEvents cboScanMode As System.Windows.Forms.ComboBox
    Friend WithEvents lblAdapters As System.Windows.Forms.Label
    Friend WithEvents numMinMB As System.Windows.Forms.NumericUpDown
    Friend WithEvents lblMinMB As System.Windows.Forms.Label
    Friend WithEvents numMinRamMB As System.Windows.Forms.NumericUpDown
    Friend WithEvents lblMinRamMB As System.Windows.Forms.Label
    Friend WithEvents numMinCpuPercent As System.Windows.Forms.NumericUpDown
    Friend WithEvents lblMinCpuPercent As System.Windows.Forms.Label
    Friend WithEvents btnScan As System.Windows.Forms.Button
    Friend WithEvents btnGameSession As System.Windows.Forms.Button
    Friend WithEvents tlpBottom As System.Windows.Forms.TableLayoutPanel
    Friend WithEvents pnlBadges As System.Windows.Forms.FlowLayoutPanel
    Friend WithEvents lblBadgeClosable As System.Windows.Forms.Label
    Friend WithEvents lblBadgeProtected As System.Windows.Forms.Label
    Friend WithEvents lblStatus As System.Windows.Forms.Label
    Friend WithEvents tlpButtons As System.Windows.Forms.TableLayoutPanel
    Friend WithEvents btnCloseSelected As System.Windows.Forms.Button
    Friend WithEvents btnCloseAll As System.Windows.Forms.Button

End Class
End Namespace