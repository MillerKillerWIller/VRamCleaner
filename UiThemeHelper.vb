Imports System
Imports System.Drawing
Imports System.Drawing.Drawing2D
Imports System.Reflection
Imports System.Windows.Forms

Namespace VRAMCleanStarLite

    ''' <summary>
    ''' Zentrale Theme- und Styling-Hilfsklasse für modernes Dark-Mode UI.
    ''' Enthält Farben, Fonts, abgerundete Buttons, Grid-Styling und Custom Painting.
    ''' </summary>
    Public NotInheritable Class UiThemeHelper

        ' ========== FARBPALETTE (Clean Dark Mode) ==========
        Public Shared ReadOnly ColorBg As Color = ColorTranslator.FromHtml("#18181B")        ' Hintergrund
        Public Shared ReadOnly ColorCard As Color = ColorTranslator.FromHtml("#202024")      ' Karten/Panel-Flächen
        Public Shared ReadOnly ColorBorder As Color = ColorTranslator.FromHtml("#2E2E34")    ' Rahmen/Trennlinien
        Public Shared ReadOnly ColorTextPrimary As Color = ColorTranslator.FromHtml("#F4F4F5") ' Primärtext
        Public Shared ReadOnly ColorTextSecondary As Color = ColorTranslator.FromHtml("#A1A1AA") ' Sekundärtext
        Public Shared ReadOnly ColorTextMuted As Color = ColorTranslator.FromHtml("#71717A")   ' Gedämpfter Text
        Public Shared ReadOnly ColorTextError As Color = ColorTranslator.FromHtml("#F87171")   ' Fehlerhinweis

        ' Akzentfarben mit Hover-States
        Public Shared ReadOnly ColorAccentScan As Color = ColorTranslator.FromHtml("#3B82F6")
        Public Shared ReadOnly ColorAccentScanHover As Color = ColorTranslator.FromHtml("#2563EB")
        Public Shared ReadOnly ColorAccentScanPressed As Color = ColorTranslator.FromHtml("#1D4ED8")

        Public Shared ReadOnly ColorAccentCloseSelected As Color = ColorTranslator.FromHtml("#10B981")
        Public Shared ReadOnly ColorAccentCloseSelectedHover As Color = ColorTranslator.FromHtml("#059669")
        Public Shared ReadOnly ColorAccentCloseSelectedPressed As Color = ColorTranslator.FromHtml("#047857")

        Public Shared ReadOnly ColorAccentCloseAll As Color = ColorTranslator.FromHtml("#EF4444")
        Public Shared ReadOnly ColorAccentCloseAllHover As Color = ColorTranslator.FromHtml("#DC2626")
        Public Shared ReadOnly ColorAccentCloseAllPressed As Color = ColorTranslator.FromHtml("#B91C1C")

        ' Sektion-Indikatoren
        Public Shared ReadOnly ColorSectionClosable As Color = ColorTranslator.FromHtml("#3B82F6")  ' Blau
        Public Shared ReadOnly ColorSectionProtected As Color = ColorTranslator.FromHtml("#F59E0B")  ' Amber

        ' ListView Row Colors
        Public Shared ReadOnly ColorRowEven As Color = ColorTranslator.FromHtml("#202024")
        Public Shared ReadOnly ColorRowOdd As Color = ColorTranslator.FromHtml("#1E1E22")
        Public Shared ReadOnly ColorRowHover As Color = ColorTranslator.FromHtml("#2A2A30")
        Public Shared ReadOnly ColorRowSelected As Color = ColorTranslator.FromHtml("#3B82F6")

        ' Checkbox
        Public Shared ReadOnly ColorCheckBoxBorder As Color = ColorTranslator.FromHtml("#52525B")
        Public Shared ReadOnly ColorCheckBoxCheck As Color = ColorTranslator.FromHtml("#3B82F6")
        Public Shared ReadOnly ColorCheckBoxBg As Color = ColorTranslator.FromHtml("#27272A")

        ' ========== TYPOGRAFIE ==========
        Public Shared ReadOnly FontFamilyName As String = "Segoe UI"
        Public Shared ReadOnly FontHeader As Font = New Font(FontFamilyName, 11.5F, FontStyle.Bold, GraphicsUnit.Point)
        Public Shared ReadOnly FontSectionHeader As Font = New Font(FontFamilyName, 9.5F, FontStyle.Bold, GraphicsUnit.Point)
        Public Shared ReadOnly FontBody As Font = New Font(FontFamilyName, 9.25F, FontStyle.Regular, GraphicsUnit.Point)
        Public Shared ReadOnly FontBodySmall As Font = New Font(FontFamilyName, 8.5F, FontStyle.Regular, GraphicsUnit.Point)
        Public Shared ReadOnly FontMonospace As Font = New Font("Consolas", 9.25F, FontStyle.Regular, GraphicsUnit.Point)
        Public Shared ReadOnly FontButton As Font = New Font(FontFamilyName, 9.5F, FontStyle.Bold, GraphicsUnit.Point)

        ' ========== ABSTÄNDE ==========
        Public Shared ReadOnly PaddingOuter As Padding = New Padding(16)
        Public Shared ReadOnly PaddingInner As Padding = New Padding(12)
        Public Shared ReadOnly PaddingButton As Padding = New Padding(18, 8, 18, 8)
        Public Shared ReadOnly SpacingSmall As Integer = 8
        Public Shared ReadOnly SpacingMedium As Integer = 12
        Public Shared ReadOnly SpacingLarge As Integer = 16
        Public Shared ReadOnly RowHeight As Integer = 32
        Public Shared ReadOnly HeaderHeight As Integer = 28
        Public Shared ReadOnly CornerRadius As Integer = 6
        Public Shared ReadOnly ButtonCornerRadius As Integer = 8

        ' ========== BUTTON-STATE ENUM ==========
        Public Enum ButtonState
            Normal
            Hover
            Pressed
            Disabled
        End Enum

        ' ========== THEME ANWENDEN AUF FORM ==========
        Public Shared Sub ApplyTheme(form As Form)
            form.BackColor = ColorBg
            form.Font = FontBody
            form.ForeColor = ColorTextPrimary
            ' DoubleBuffered via Reflection setzen (ist Protected in .NET Framework)
            Dim prop = GetType(Control).GetProperty("DoubleBuffered", BindingFlags.NonPublic Or BindingFlags.Instance)
            If prop IsNot Nothing Then prop.SetValue(form, True, Nothing)
        End Sub

        ' ========== PANEL/KARTE STYLEN ==========
        Public Shared Sub StyleCard(panel As Panel)
            panel.BackColor = ColorCard
            panel.Padding = PaddingInner
        End Sub

        Public Shared Sub StyleHeaderPanel(panel As Panel)
            panel.BackColor = ColorBg
            panel.Padding = PaddingOuter
        End Sub

        ' ========== LABEL STYLES ==========
        Public Shared Sub StyleLabelPrimary(lbl As Label)
            lbl.Font = FontBody
            lbl.ForeColor = ColorTextPrimary
            lbl.BackColor = Color.Transparent
        End Sub

        Public Shared Sub StyleLabelSecondary(lbl As Label)
            lbl.Font = FontBodySmall
            lbl.ForeColor = ColorTextSecondary
            lbl.BackColor = Color.Transparent
        End Sub

        Public Shared Sub StyleLabelMuted(lbl As Label)
            lbl.Font = FontBodySmall
            lbl.ForeColor = ColorTextMuted
            lbl.BackColor = Color.Transparent
        End Sub

        Public Shared Sub StyleLabelError(lbl As Label)
            lbl.Font = FontBodySmall
            lbl.ForeColor = ColorTextError
            lbl.BackColor = Color.Transparent
        End Sub

        Public Shared Sub StyleSectionHeader(lbl As Label, text As String, indicatorColor As Color, count As Integer)
            lbl.Text = String.Format("  {0}  ({1})", text, count)
            lbl.Font = FontSectionHeader
            lbl.ForeColor = ColorTextPrimary
            lbl.BackColor = ColorCard
            lbl.Padding = New Padding(12, 6, 12, 6)
            lbl.AutoSize = True
            lbl.MinimumSize = New Size(0, HeaderHeight)
            ' Indicator wird im Paint-Event gezeichnet
            lbl.Tag = indicatorColor
        End Sub

        ' ========== NUMERICUPDOWN STYLEN ==========
        Public Shared Sub StyleNumericUpDown(nud As NumericUpDown)
            nud.BackColor = ColorCard
            nud.ForeColor = ColorTextPrimary
            nud.BorderStyle = BorderStyle.FixedSingle
            nud.Font = FontBody
            nud.TextAlign = HorizontalAlignment.Right
        End Sub

        ' ========== ABGERUNDETE BUTTONS ==========
        Public Shared Sub StyleRoundedButton(btn As Button, baseColor As Color, hoverColor As Color, pressedColor As Color)
            btn.FlatStyle = FlatStyle.Flat
            btn.FlatAppearance.BorderSize = 0
            btn.FlatAppearance.MouseOverBackColor = Color.Transparent
            btn.FlatAppearance.MouseDownBackColor = Color.Transparent
            btn.BackColor = baseColor
            btn.ForeColor = Color.White
            btn.Font = FontButton
            btn.Cursor = Cursors.Hand
            btn.Padding = PaddingButton
            btn.AutoSize = False
            btn.Height = 36
            btn.MinimumSize = New Size(100, 36)

            ' State-Tracking via Tag
            btn.Tag = New ButtonStateInfo With {
                .BaseColor = baseColor,
                .HoverColor = hoverColor,
                .PressedColor = pressedColor,
                .CurrentState = ButtonState.Normal
            }

            ' Event-Handler für Hover/Pressed
            AddHandler btn.MouseEnter, AddressOf OnButtonMouseEnter
            AddHandler btn.MouseLeave, AddressOf OnButtonMouseLeave
            AddHandler btn.MouseDown, AddressOf OnButtonMouseDown
            AddHandler btn.MouseUp, AddressOf OnButtonMouseUp
            AddHandler btn.Paint, AddressOf OnButtonPaint
            AddHandler btn.EnabledChanged, AddressOf OnButtonEnabledChanged
        End Sub

        Public Shared Sub UpdateRoundedButtonStyle(btn As Button, baseColor As Color, hoverColor As Color, pressedColor As Color)
            Dim info = TryCast(btn.Tag, ButtonStateInfo)
            If info Is Nothing Then
                StyleRoundedButton(btn, baseColor, hoverColor, pressedColor)
                Return
            End If
            info.BaseColor = baseColor
            info.HoverColor = hoverColor
            info.PressedColor = pressedColor
            info.CurrentState = If(btn.Enabled, ButtonState.Normal, ButtonState.Disabled)
            btn.Invalidate()
        End Sub

        Private Class ButtonStateInfo
            Public BaseColor As Color
            Public HoverColor As Color
            Public PressedColor As Color
            Public CurrentState As ButtonState
        End Class

        Private Shared Sub OnButtonMouseEnter(sender As Object, e As EventArgs)
            Dim btn = DirectCast(sender, Button)
            If Not btn.Enabled Then Return
            Dim info = DirectCast(btn.Tag, ButtonStateInfo)
            info.CurrentState = ButtonState.Hover
            btn.Invalidate()
        End Sub

        Private Shared Sub OnButtonMouseLeave(sender As Object, e As EventArgs)
            Dim btn = DirectCast(sender, Button)
            Dim info = DirectCast(btn.Tag, ButtonStateInfo)
            info.CurrentState = ButtonState.Normal
            btn.Invalidate()
        End Sub

        Private Shared Sub OnButtonMouseDown(sender As Object, e As MouseEventArgs)
            Dim btn = DirectCast(sender, Button)
            If Not btn.Enabled OrElse e.Button <> MouseButtons.Left Then Return
            Dim info = DirectCast(btn.Tag, ButtonStateInfo)
            info.CurrentState = ButtonState.Pressed
            btn.Invalidate()
        End Sub

        Private Shared Sub OnButtonMouseUp(sender As Object, e As MouseEventArgs)
            Dim btn = DirectCast(sender, Button)
            If Not btn.Enabled Then Return
            Dim info = DirectCast(btn.Tag, ButtonStateInfo)
            info.CurrentState = If(btn.ClientRectangle.Contains(e.Location), ButtonState.Hover, ButtonState.Normal)
            btn.Invalidate()
        End Sub

        Private Shared Sub OnButtonEnabledChanged(sender As Object, e As EventArgs)
            Dim btn = DirectCast(sender, Button)
            Dim info = DirectCast(btn.Tag, ButtonStateInfo)
            info.CurrentState = If(btn.Enabled, ButtonState.Normal, ButtonState.Disabled)
            btn.Invalidate()
        End Sub

        Private Shared Sub OnButtonPaint(sender As Object, e As PaintEventArgs)
            Dim btn = DirectCast(sender, Button)
            Dim info = DirectCast(btn.Tag, ButtonStateInfo)

            Dim backColor As Color
            Select Case info.CurrentState
                Case ButtonState.Hover : backColor = info.HoverColor
                Case ButtonState.Pressed : backColor = info.PressedColor
                Case ButtonState.Disabled : backColor = ControlPaint.Dark(info.BaseColor, 0.5F)
                Case Else : backColor = info.BaseColor
            End Select

            ' Abgerundetes Rechteck zeichnen
            Using path = CreateRoundedRect(btn.ClientRectangle, ButtonCornerRadius)
                Using brush = New SolidBrush(backColor)
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
                    e.Graphics.FillPath(brush, path)
                End Using
            End Using

            ' Text zentriert zeichnen
            TextRenderer.DrawText(e.Graphics, btn.Text, btn.Font, btn.ClientRectangle, btn.ForeColor,
                TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)
        End Sub

        ' ========== TABCONTROL MODERN STYLEN ==========
        Public Shared Sub StyleTabControl(tab As TabControl)
            tab.DrawMode = TabDrawMode.OwnerDrawFixed
            tab.Appearance = TabAppearance.Normal
            tab.SizeMode = TabSizeMode.Fixed
            tab.ItemSize = New Size(190, 34)
            tab.Font = FontSectionHeader
            tab.BackColor = ColorBg
            tab.ForeColor = ColorTextPrimary
            AddHandler tab.DrawItem, AddressOf OnTabDrawItem
        End Sub

        Private Shared Sub OnTabDrawItem(sender As Object, e As DrawItemEventArgs)
            Dim tab = TryCast(sender, TabControl)
            If tab Is Nothing OrElse e.Index < 0 OrElse e.Index >= tab.TabPages.Count Then Return
            Dim selected = (e.Index = tab.SelectedIndex)
            Dim bounds = e.Bounds
            Using bg As New SolidBrush(If(selected, ColorBg, ColorCard))
                e.Graphics.FillRectangle(bg, bounds)
            End Using
            If selected Then
                Using accent As New SolidBrush(ColorAccentScan)
                    e.Graphics.FillRectangle(accent, New Rectangle(bounds.Left + 12, bounds.Bottom - 3, bounds.Width - 24, 3))
                End Using
            End If
            Dim textRect = New Rectangle(bounds.Left + 10, bounds.Top, bounds.Width - 20, bounds.Height - 4)
            TextRenderer.DrawText(e.Graphics, tab.TabPages(e.Index).Text, tab.Font, textRect,
                If(selected, ColorTextPrimary, ColorTextSecondary),
                TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis)
        End Sub

        ' ========== LISTVIEW MODERN STYLEN ==========
        Public Shared Sub StyleListView(lv As ListView)
            lv.BackColor = ColorCard
            lv.ForeColor = ColorTextPrimary
            lv.BorderStyle = BorderStyle.None
            lv.FullRowSelect = True
            lv.HideSelection = False
            lv.View = View.Details
            lv.OwnerDraw = True
            lv.HeaderStyle = ColumnHeaderStyle.Nonclickable
            lv.GridLines = False
            lv.MultiSelect = True
            lv.Font = FontBody
        End Sub

        ' ========== CHECKBOX / TEXTBOX / LISTBOX STYLEN ==========
        Public Shared Sub StyleCheckBox(chk As CheckBox)
            chk.BackColor = ColorBg
            chk.ForeColor = ColorTextPrimary
            chk.Font = FontBody
            chk.AutoSize = True
            chk.UseVisualStyleBackColor = False
        End Sub

        Public Shared Sub StyleTextBox(tb As TextBox)
            tb.BackColor = ColorCard
            tb.ForeColor = ColorTextPrimary
            tb.BorderStyle = BorderStyle.FixedSingle
            tb.Font = FontBody
        End Sub

        Public Shared Sub StyleListBox(lb As ListBox)
            lb.BackColor = ColorCard
            lb.ForeColor = ColorTextPrimary
            lb.BorderStyle = BorderStyle.FixedSingle
            lb.Font = FontBody
            lb.IntegralHeight = False
        End Sub

        ' ========== COMBOBOX STYLEN ==========
        Public Shared Sub StyleComboBox(cbo As ComboBox)
            cbo.BackColor = ColorCard
            cbo.ForeColor = ColorTextPrimary
            cbo.FlatStyle = FlatStyle.Flat
            cbo.Font = FontBody
            cbo.DropDownStyle = ComboBoxStyle.DropDownList
            cbo.DrawMode = DrawMode.OwnerDrawFixed
            cbo.ItemHeight = 22
            AddHandler cbo.DrawItem, AddressOf OnComboDrawItem
        End Sub

        Private Shared Sub OnComboDrawItem(sender As Object, e As DrawItemEventArgs)
            If e.Index < 0 Then Return
            Dim cbo = DirectCast(sender, ComboBox)
            Dim isSelected = (e.State And DrawItemState.Selected) = DrawItemState.Selected
            Dim backColor = If(isSelected, ColorAccentScan, ColorCard)
            Using brush = New SolidBrush(backColor)
                e.Graphics.FillRectangle(brush, e.Bounds)
            End Using
            TextRenderer.DrawText(e.Graphics, cbo.Items(e.Index).ToString(), cbo.Font, e.Bounds,
                If(isSelected, Color.White, ColorTextPrimary),
                TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)
        End Sub

        ' ColumnHeader Paint für dunkle Header
        Public Shared Sub DrawListViewHeader(sender As Object, e As DrawListViewColumnHeaderEventArgs)
            e.DrawDefault = False
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias

            Dim lv = DirectCast(sender, ListView)
            Dim isCheckboxColumn = (lv.CheckBoxes AndAlso e.ColumnIndex = 0)

            Using bgBrush = New SolidBrush(ColorCard)
                e.Graphics.FillRectangle(bgBrush, e.Bounds)
            End Using

            ' Untere Trennlinie
            Using pen = New Pen(ColorBorder)
                e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1)
            End Using

            If isCheckboxColumn Then
                ' Checkbox im Header zeichnen (zentriert)
                Dim boxSize = 16
                Dim boxX = e.Bounds.Left + (e.Bounds.Width - boxSize) \ 2
                Dim boxY = e.Bounds.Top + (e.Bounds.Height - boxSize) \ 2
                Dim boxRect = New Rectangle(boxX, boxY, boxSize, boxSize)

                ' Checkbox-Hintergrund
                Using bgBrush = New SolidBrush(ColorCheckBoxBg)
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
                    e.Graphics.FillRectangle(bgBrush, boxRect)
                End Using

                ' Checkbox-Rahmen
                Using pen = New Pen(ColorCheckBoxBorder, 2)
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias
                    e.Graphics.DrawRectangle(pen, boxRect.X, boxRect.Y, boxRect.Width - 1, boxRect.Height - 1)
                End Using

                ' Nicht alle Checked - keine Haken, nur leere Box
            Else
                ' Header-Text
                Dim textRect = New Rectangle(e.Bounds.Left + 12, e.Bounds.Top, e.Bounds.Width - 24, e.Bounds.Height)
                Dim headerFlags = TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis
                If e.Header.TextAlign = HorizontalAlignment.Right Then
                    headerFlags = headerFlags Or TextFormatFlags.Right
                Else
                    headerFlags = headerFlags Or TextFormatFlags.Left
                End If
                TextRenderer.DrawText(e.Graphics, e.Header.Text, FontSectionHeader, textRect, ColorTextSecondary, headerFlags)
            End If
        End Sub

        ' SubItem Paint für Zeilen (Zebra-Striping, Hover, ProgressBar in VRAM-Spalte)
        Public Shared Sub DrawListViewSubItem(sender As Object, e As DrawListViewSubItemEventArgs)
            e.DrawDefault = False

            Dim item = e.Item
            Dim subItem = e.SubItem
            Dim bounds = e.Bounds
            Dim rowIndex = item.Index
            Dim isHovered = (item.ListView.Focused AndAlso item.Selected) OrElse IsMouseOverItem(item.ListView, bounds)
            Dim isSelected = item.Selected AndAlso item.ListView.Focused

            ' Hintergrund
            Dim rowBackColor As Color
            If isSelected Then
                rowBackColor = ColorRowSelected
            ElseIf isHovered Then
                rowBackColor = ColorRowHover
            ElseIf rowIndex Mod 2 = 0 Then
                rowBackColor = ColorRowEven
            Else
                rowBackColor = ColorRowOdd
            End If

            Using bgBrush = New SolidBrush(rowBackColor)
                e.Graphics.FillRectangle(bgBrush, bounds)
            End Using

            ' Trennlinie unten
            Using pen = New Pen(ColorBorder)
                e.Graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right, bounds.Bottom - 1)
            End Using

            ' Textformat
            Dim textFormat = TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix Or TextFormatFlags.EndEllipsis
            Dim textColor = If(isSelected, Color.White, ColorTextPrimary)
            Dim textRect = New Rectangle(bounds.Left + 12, bounds.Top, bounds.Width - 24, bounds.Height)

            ' Spalten-spezifische Ausrichtung
            If item.ListView.Name = "lvBenchmarkDetails" Then
                If e.ColumnIndex = 3 Then
                    textFormat = textFormat Or TextFormatFlags.Right
                    textRect = New Rectangle(bounds.Left, bounds.Top, bounds.Width - 12, bounds.Height)
                Else
                    textFormat = textFormat Or TextFormatFlags.Left
                End If
            Else
                Select Case e.ColumnIndex
                    Case 0 ' PID - Checkbox in erster Spalte für Closable
                        If item.ListView.Name = "lvClosable" AndAlso e.ColumnIndex = 0 Then
                            DrawCheckBox(e.Graphics, bounds, item.Checked, isSelected)
                            Return
                        End If
                        textFormat = textFormat Or TextFormatFlags.Left
                        textRect.X += 4

                    Case 1 ' Name
                        textFormat = textFormat Or TextFormatFlags.Left

                    Case 2 ' VRAM (MB) - mit ProgressBar
                        If item.Tag IsNot Nothing AndAlso TypeOf item.Tag Is ProcessInfo Then
                            Dim pInfo = DirectCast(item.Tag, ProcessInfo)
                            Dim maxVram = 0.0
                            If item.ListView.Name = "lvClosable" Then
                                maxVram = GetMaxVramCache("closable")
                            ElseIf item.ListView.Name = "lvProtected" Then
                                maxVram = GetMaxVramCache("protected")
                            End If
                            DrawVramCellWithProgress(e.Graphics, bounds, pInfo, isSelected, rowBackColor, maxVram)
                            Return
                        End If
                        textFormat = textFormat Or TextFormatFlags.Right
                        textRect = New Rectangle(bounds.Left, bounds.Top, bounds.Width - 12, bounds.Height)

                    Case 3 ' RAM (MB)
                        textFormat = textFormat Or TextFormatFlags.Right
                        textRect = New Rectangle(bounds.Left, bounds.Top, bounds.Width - 12, bounds.Height)

                    Case 4 ' CPU (%)
                        textFormat = textFormat Or TextFormatFlags.Right
                        textRect = New Rectangle(bounds.Left, bounds.Top, bounds.Width - 12, bounds.Height)

                    Case Else ' Kategorie / Grund / Fenstertitel
                        textFormat = textFormat Or TextFormatFlags.Left
                End Select
            End If

            TextRenderer.DrawText(e.Graphics, subItem.Text, FontBody, textRect, textColor, textFormat)
        End Sub

        ' Cursorposition wird pro Paint-Burst (<=30 ms) nur einmal per P/Invoke gelesen;
        ' PointToClient (Rechenoperation) bleibt pro Zelle. Owner-Draw hat kein
        ' "pro Durchlauf"-Event, daher Zeit-Cache.
        Private Shared _cursorScreenPos As Point
        Private Shared _cursorPosTick As Integer = -10000

        ' Prüft ob Maus über Item
        Private Shared Function IsMouseOverItem(lv As ListView, bounds As Rectangle) As Boolean
            Try
                Dim now = Environment.TickCount
                If now - _cursorPosTick >= 30 Then
                    _cursorScreenPos = Cursor.Position
                    _cursorPosTick = now
                End If
                Dim pt = lv.PointToClient(_cursorScreenPos)
                Return bounds.Contains(pt)
            Catch
                Return False
            End Try
        End Function

        ' Fixe GDI-Objekte fuer die Checkbox: einmal erzeugt, app-weit wiederverwendet
        ' (wie die statischen Fonts oben). Nie pro Paint neu erzeugen/disposen.
        Private Shared ReadOnly CheckBoxBgBrush As New SolidBrush(ColorCheckBoxBg)
        Private Shared ReadOnly CheckBoxBorderPen As New Pen(ColorCheckBoxBorder, 2F)
        Private Shared ReadOnly CheckBoxCheckedBorderPen As New Pen(ColorCheckBoxCheck, 2F)
        Private Shared ReadOnly CheckBoxCheckPen As New Pen(ColorCheckBoxCheck, 2.5F)
        ' Hak-Offsets relativ zur Checkbox-Ecke (Box ist 18x18)
        Private Shared ReadOnly CheckBoxCheckOffsets As Point() = {New Point(4, 9), New Point(8, 13), New Point(14, 3)}

        ' Checkbox zeichnen
        Private Shared Sub DrawCheckBox(g As Graphics, bounds As Rectangle, checked As Boolean, selected As Boolean)
            Dim boxSize = 18
            Dim boxX = bounds.Left + (bounds.Width - boxSize) \ 2
            Dim boxY = bounds.Top + (bounds.Height - boxSize) \ 2
            Dim boxRect = New Rectangle(boxX, boxY, boxSize, boxSize)

            g.SmoothingMode = SmoothingMode.AntiAlias

            ' Hintergrund
            g.FillRectangle(CheckBoxBgBrush, boxRect)

            ' Rahmen (checked-Rahmen ist farbig wie vorher)
            g.DrawRectangle(If(checked, CheckBoxCheckedBorderPen, CheckBoxBorderPen), boxRect.X, boxRect.Y, boxRect.Width - 1, boxRect.Height - 1)

            ' Haken
            If checked Then
                Dim pts(CheckBoxCheckOffsets.Length - 1) As Point
                For i As Integer = 0 To CheckBoxCheckOffsets.Length - 1
                    pts(i) = New Point(boxRect.Left + CheckBoxCheckOffsets(i).X, boxRect.Top + CheckBoxCheckOffsets(i).Y)
                Next
                g.DrawLines(CheckBoxCheckPen, pts)
            End If
        End Sub

        ' VRAM-Zelle mit ProgressBar zeichnen
        Private Shared Sub DrawVramCellWithProgress(g As Graphics, bounds As Rectangle, pInfo As ProcessInfo, isSelected As Boolean, rowBackColor As Color, maxVram As Double)
            Dim progressWidth As Integer = 0
            If pInfo.VRAM_MB > 0 AndAlso maxVram > 0 Then
                progressWidth = CInt((bounds.Width - 24) * (pInfo.VRAM_MB / maxVram))
                progressWidth = Math.Max(0, Math.Min(bounds.Width - 24, progressWidth))
            End If
            Dim barRect = New Rectangle(bounds.Left + 12, bounds.Top + 8, progressWidth, bounds.Height - 16)
            Dim textRect = New Rectangle(bounds.Left, bounds.Top, bounds.Width - 12, bounds.Height)

            ' ProgressBar-Hintergrund
            If progressWidth > 0 Then
                Dim barColor = If(isSelected, Color.FromArgb(180, Color.White), Color.FromArgb(120, ColorAccentScan))
                Using brush = New SolidBrush(barColor)
                    g.SmoothingMode = SmoothingMode.AntiAlias
                    Using path = CreateRoundedRect(barRect, 3)
                        g.FillPath(brush, path)
                    End Using
                End Using
            End If

            ' VRAM-Text rechtsbündig (Monospace für saubere Spalten)
            Dim vramText = pInfo.VRAM_MB.ToString("F1")
            Dim textColor = If(isSelected, Color.White, ColorTextPrimary)
            TextRenderer.DrawText(g, vramText, FontMonospace, textRect, textColor,
                TextFormatFlags.Right Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)
        End Sub

        ' Hilfsfunktion für Max VRAM - wird pro Liste gecacht
        Private Shared maxVramCache As New Dictionary(Of String, Double)()

        Public Shared Sub SetMaxVramCache(key As String, value As Double)
            maxVramCache(key) = value
        End Sub

        Public Shared Function GetMaxVramCache(key As String) As Double
            If maxVramCache.ContainsKey(key) Then Return maxVramCache(key)
            Return 0
        End Function

        ' ========== ABGERUNDETES RECHTECK HILFSFUNKTION ==========
        Public Shared Function CreateRoundedRect(rect As Rectangle, radius As Integer) As GraphicsPath
            Dim path As New GraphicsPath()
            Dim d = radius * 2
            Dim r = New Rectangle(rect.Left, rect.Top, d, d)

            path.AddArc(r, 180, 90) ' Top-Left
            r.X = rect.Right - d
            path.AddArc(r, 270, 90) ' Top-Right
            r.Y = rect.Bottom - d
            path.AddArc(r, 0, 90) ' Bottom-Right
            r.X = rect.Left
            path.AddArc(r, 90, 90) ' Bottom-Left
            path.CloseFigure()
            Return path
        End Function

        ' ========== GPU ADAPTER BADGE/CHIP ==========
        Public Shared Sub DrawAdapterBadge(g As Graphics, bounds As Rectangle, text As String)
            Dim padding = New Padding(10, 4, 10, 4)
            Dim textSize = TextRenderer.MeasureText(text, FontBodySmall)
            Dim badgeWidth = textSize.Width + padding.Left + padding.Right
            Dim badgeHeight = textSize.Height + padding.Top + padding.Bottom
            Dim badgeRect = New Rectangle(bounds.Right - badgeWidth - 4, bounds.Top + (bounds.Height - badgeHeight) \ 2, badgeWidth, badgeHeight)

            Using path = CreateRoundedRect(badgeRect, badgeHeight \ 2)
                Using brush = New SolidBrush(ColorCard)
                    g.SmoothingMode = SmoothingMode.AntiAlias
                    g.FillPath(brush, path)
                End Using
                Using pen = New Pen(ColorBorder)
                    g.SmoothingMode = SmoothingMode.AntiAlias
                    g.DrawPath(pen, path)
                End Using
            End Using

            Dim textRect = New Rectangle(badgeRect.Left + padding.Left, badgeRect.Top + padding.Top, textSize.Width, textSize.Height)
            TextRenderer.DrawText(g, text, FontBodySmall, textRect, ColorTextSecondary,
                TextFormatFlags.HorizontalCenter Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)
        End Sub

        ' ========== FOOTER STAT BADGES ==========
        Public Shared Sub DrawStatBadge(g As Graphics, bounds As Rectangle, label As String, value As String, valueColor As Color)
            Dim labelSize = TextRenderer.MeasureText(label, FontBodySmall)
            Dim valueSize = TextRenderer.MeasureText(value, FontBody)
            Dim badgeWidth = labelSize.Width + valueSize.Width + 24
            Dim badgeHeight = Math.Max(labelSize.Height, valueSize.Height) + 10
            Dim badgeRect = New Rectangle(bounds.X, bounds.Y, badgeWidth, badgeHeight)

            Using path = CreateRoundedRect(badgeRect, badgeHeight \ 2)
                Using brush = New SolidBrush(ColorCard)
                    g.SmoothingMode = SmoothingMode.AntiAlias
                    g.FillPath(brush, path)
                End Using
                Using pen = New Pen(ColorBorder)
                    g.SmoothingMode = SmoothingMode.AntiAlias
                    g.DrawPath(pen, path)
                End Using
            End Using

            Dim labelRect = New Rectangle(badgeRect.Left + 10, badgeRect.Top, labelSize.Width, badgeRect.Height)
            TextRenderer.DrawText(g, label, FontBodySmall, labelRect, ColorTextSecondary,
                TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)

            Dim valueRect = New Rectangle(badgeRect.Left + 10 + labelSize.Width + 4, badgeRect.Top, valueSize.Width, badgeRect.Height)
            TextRenderer.DrawText(g, value, FontBody, valueRect, valueColor,
                TextFormatFlags.Left Or TextFormatFlags.VerticalCenter Or TextFormatFlags.NoPrefix)
        End Sub

    End Class

    ''' <summary>
    ''' TabControl mit dunkler Restfläche (Header rechts der Tabs und Ränder um die TabPage).
    ''' </summary>
    Public Class DarkTabControl
        Inherits TabControl

        Protected Overrides Sub WndProc(ByRef m As Message)
            MyBase.WndProc(m)
            If m.Msg = &HF Then
                Using g = Graphics.FromHwnd(Handle)
                    PaintAround(g)
                End Using
            ElseIf (m.Msg = &H317 OrElse m.Msg = &H318) AndAlso m.WParam <> IntPtr.Zero Then
                Using g = Graphics.FromHdc(m.WParam)
                    PaintAround(g)
                End Using
            End If
        End Sub

        Private Sub PaintAround(g As Graphics)
            Using region = New Region(ClientRectangle)
                Dim dr = DisplayRectangle
                If dr.Width > 0 AndAlso dr.Height > 0 Then region.Exclude(dr)
                For i As Integer = 0 To TabCount - 1
                    Dim tr = GetTabRect(i)
                    If tr.Width > 0 AndAlso tr.Height > 0 Then
                        tr.Inflate(-2, -2)
                        region.Exclude(tr)
                    End If
                Next
                Using brush = New SolidBrush(UiThemeHelper.ColorBg)
                    g.FillRegion(brush, region)
                End Using
            End Using
        End Sub
    End Class

End Namespace