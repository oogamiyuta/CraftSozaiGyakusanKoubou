Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.IO
Imports System.Windows.Forms

' クラフト素材逆算工房(無料版): レシピ登録・JSON保存・単一目標の逆算
Public Class MainForm
    Inherits Form

    Private _book As RecipeBook = TestDataFactory.SampleBook()
    Private _lastText As String = ""

    Private ReadOnly _bookNameBox As New TextBox()
    Private ReadOnly _recipeList As New ListBox()
    Private ReadOnly _outputBox As New TextBox()
    Private ReadOnly _yieldBox As New NumericUpDown()
    Private ReadOnly _secondsBox As New NumericUpDown()
    Private ReadOnly _ingredientsBox As New TextBox()
    Private ReadOnly _targetBox As New ComboBox()
    Private ReadOnly _targetQtyBox As New NumericUpDown()
    Private ReadOnly _inventoryBox As New TextBox()
    Private ReadOnly _grid As New DataGridView()
    Private ReadOnly _statusLabel As New Label()

    Public Sub New()
        Text = "クラフト素材逆算工房(無料版)"
        ClientSize = New Size(1010, 780)
        MinimumSize = New Size(900, 640)
        Font = New Font("Yu Gothic UI", 10)
        StartPosition = FormStartPosition.CenterScreen
        BuildLayout()
        Dim adItems = HouseAds.CommonItems()
        adItems.Insert(0, New HouseAdItem("有料版では複数目標の合算・毎分生産モード・CSV書き出し・ゲーム別プロファイルが使えます(980円・買い切り・広告なし) BOOTHで見る", "https://yuta-vtuber.booth.pm/"))
        Dim adBanner As New HouseAdBanner(adItems)
        Controls.Add(adBanner)
        adBanner.BringToFront()
        RefreshRecipeList()
        _bookNameBox.Text = _book.Name
    End Sub

    Private Function MakeLabel(text As String, x As Integer, y As Integer, w As Integer) As Label
        Dim lbl As New Label With {.Text = text, .Location = New Point(x, y), .Size = New Size(w, 22)}
        Controls.Add(lbl)
        Return lbl
    End Function

    Private Function MakeButton(text As String, x As Integer, y As Integer, w As Integer,
                                handler As EventHandler) As Button
        Dim btn As New Button With {.Text = text, .Location = New Point(x, y), .Size = New Size(w, 34)}
        AddHandler btn.Click, handler
        Controls.Add(btn)
        Return btn
    End Function

    Private Sub BuildLayout()
        ' ===== 左: レシピ集 =====
        MakeLabel("レシピ集の名前", 12, 12, 160)
        _bookNameBox.Location = New Point(12, 36)
        _bookNameBox.Size = New Size(388, 28)
        Controls.Add(_bookNameBox)

        MakeLabel("登録レシピ(クリックで編集欄へ)", 12, 72, 320)
        _recipeList.Location = New Point(12, 96)
        _recipeList.Size = New Size(388, 190)
        AddHandler _recipeList.SelectedIndexChanged, AddressOf OnRecipeSelected
        Controls.Add(_recipeList)

        MakeLabel("成果物", 12, 296, 80)
        _outputBox.Location = New Point(92, 292)
        _outputBox.Size = New Size(150, 28)
        Controls.Add(_outputBox)
        MakeLabel("できる個数", 252, 296, 80)
        _yieldBox.Location = New Point(332, 292)
        _yieldBox.Size = New Size(68, 28)
        _yieldBox.Minimum = 1
        _yieldBox.Maximum = 99999
        _yieldBox.Value = 1
        Controls.Add(_yieldBox)

        MakeLabel("製作時間(秒、任意)", 12, 330, 170)
        _secondsBox.Location = New Point(184, 326)
        _secondsBox.Size = New Size(100, 28)
        _secondsBox.Minimum = 0
        _secondsBox.Maximum = 99999
        _secondsBox.DecimalPlaces = 2
        _secondsBox.Increment = 0.5D
        Controls.Add(_secondsBox)
        MakeLabel("0=未設定", 296, 330, 100)

        MakeLabel("素材(1行1件「名前 個数」)", 12, 362, 320)
        _ingredientsBox.Location = New Point(12, 386)
        _ingredientsBox.Size = New Size(388, 110)
        _ingredientsBox.Multiline = True
        _ingredientsBox.ScrollBars = ScrollBars.Vertical
        Controls.Add(_ingredientsBox)

        MakeButton("レシピを追加/更新", 12, 506, 150, AddressOf OnAddRecipe)
        MakeButton("選択レシピを削除", 172, 506, 130, AddressOf OnDeleteRecipe)
        MakeButton("入力をクリア", 312, 506, 88, Sub() ClearEditor())

        MakeButton("JSONへ保存", 12, 550, 120, AddressOf OnSaveJson)
        MakeButton("JSONを読み込む", 142, 550, 140, AddressOf OnLoadJson)
        MakeButton("サンプルに戻す", 292, 550, 108, AddressOf OnLoadSample)

        Dim note As New Label With {
            .Text = "無料版: レシピ登録・JSON保存・単一目標の逆算が使えます。" & vbLf &
                    "有料版では複数目標の合算、毎分生産モード(必要機械台数)、" & vbLf &
                    "CSV書き出し、ゲーム別プロファイル、サンプル集が使えます。",
            .Location = New Point(12, 600), .Size = New Size(388, 70)}
        Controls.Add(note)

        ' ===== 右: 逆算 =====
        MakeLabel("作りたい物", 424, 12, 110)
        _targetBox.Location = New Point(424, 36)
        _targetBox.Size = New Size(220, 28)
        _targetBox.DropDownStyle = ComboBoxStyle.DropDown
        Controls.Add(_targetBox)
        MakeLabel("個数", 656, 12, 60)
        _targetQtyBox.Location = New Point(656, 36)
        _targetQtyBox.Size = New Size(84, 28)
        _targetQtyBox.Minimum = 1
        _targetQtyBox.Maximum = 999999
        _targetQtyBox.Value = 1
        Controls.Add(_targetQtyBox)
        MakeButton("逆算する", 752, 30, 110, AddressOf OnCalculate)
        MakeButton("結果をコピー", 872, 30, 126, AddressOf OnCopy)

        MakeLabel("所持数(任意、1行1件「名前 個数」)", 424, 76, 380)
        _inventoryBox.Location = New Point(424, 100)
        _inventoryBox.Size = New Size(574, 84)
        _inventoryBox.Multiline = True
        _inventoryBox.ScrollBars = ScrollBars.Vertical
        Controls.Add(_inventoryBox)

        MakeLabel("逆算結果(原材料が上。余りは端数の再利用分)", 424, 194, 460)
        _grid.Location = New Point(424, 218)
        _grid.Size = New Size(574, 414)
        _grid.AllowUserToAddRows = False
        _grid.AllowUserToDeleteRows = False
        _grid.ReadOnly = True
        _grid.RowHeadersVisible = False
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
        _grid.Columns.Add("Name", "名前")
        _grid.Columns.Add("Kind", "種別")
        _grid.Columns.Add("Needed", "必要数")
        _grid.Columns.Add("Owned", "所持数")
        _grid.Columns.Add("Shortage", "不足数")
        _grid.Columns.Add("Crafts", "製作回数")
        _grid.Columns.Add("Surplus", "余り")
        _grid.Columns(0).Width = 150
        _grid.Columns(1).Width = 76
        For i = 2 To 6
            _grid.Columns(i).Width = 69
        Next
        Controls.Add(_grid)

        _statusLabel.Location = New Point(424, 642)
        _statusLabel.Size = New Size(574, 66)
        Controls.Add(_statusLabel)
    End Sub

    Private Sub RefreshRecipeList()
        _recipeList.Items.Clear()
        _targetBox.Items.Clear()
        For Each r In _book.Recipes
            Dim ings As New List(Of String)()
            For Each ing In r.Ingredients
                ings.Add(ing.Name & " x " & NumFmt.Fmt(ing.Qty))
            Next
            _recipeList.Items.Add(r.Output & " x " & NumFmt.Fmt(r.YieldPerCraft) & " ← " & String.Join(" + ", ings))
            _targetBox.Items.Add(r.Output)
        Next
    End Sub

    Private Sub OnRecipeSelected(sender As Object, e As EventArgs)
        Dim idx = _recipeList.SelectedIndex
        If idx < 0 OrElse idx >= _book.Recipes.Count Then Return
        Dim r = _book.Recipes(idx)
        _outputBox.Text = r.Output
        _yieldBox.Value = CDec(Math.Max(1, Math.Min(99999, r.YieldPerCraft)))
        _secondsBox.Value = CDec(Math.Max(0, Math.Min(99999, r.CraftSeconds)))
        Dim lines As New List(Of String)()
        For Each ing In r.Ingredients
            lines.Add(ing.Name & " " & NumFmt.Fmt(ing.Qty))
        Next
        _ingredientsBox.Text = String.Join(vbCrLf, lines)
    End Sub

    Private Sub ClearEditor()
        _outputBox.Text = ""
        _yieldBox.Value = 1
        _secondsBox.Value = 0
        _ingredientsBox.Text = ""
        _recipeList.ClearSelected()
    End Sub

    Private Sub OnAddRecipe(sender As Object, e As EventArgs)
        Try
            Dim output = _outputBox.Text.Trim()
            If output = "" Then Throw New ArgumentException("成果物の名前を入力してください。")
            Dim parsed = Calculator.ParseNameQtyLines(_ingredientsBox.Text)
            If parsed.Count = 0 Then Throw New ArgumentException("素材を1件以上入力してください。")
            Dim recipe As New Recipe(output, CDbl(_yieldBox.Value), CDbl(_secondsBox.Value))
            For Each p In parsed
                recipe.Ingredients.Add(New Ingredient(p.Name, p.Qty))
            Next
            Dim existing = _book.Find(output)
            If existing IsNot Nothing Then
                Dim idx = _book.Recipes.IndexOf(existing)
                _book.Recipes(idx) = recipe
                _statusLabel.Text = "レシピ「" & output & "」を更新しました。"
            Else
                _book.Recipes.Add(recipe)
                _statusLabel.Text = "レシピ「" & output & "」を追加しました。"
            End If
            Dim errs = _book.Validate()
            If errs.Count > 0 Then _statusLabel.Text = String.Join(vbLf, errs)
            RefreshRecipeList()
        Catch ex As Exception
            MessageBox.Show(ex.Message, "入力エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    Private Sub OnDeleteRecipe(sender As Object, e As EventArgs)
        Dim idx = _recipeList.SelectedIndex
        If idx < 0 OrElse idx >= _book.Recipes.Count Then
            MessageBox.Show("削除するレシピを一覧から選んでください。", "確認", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Dim name = _book.Recipes(idx).Output
        _book.Recipes.RemoveAt(idx)
        RefreshRecipeList()
        ClearEditor()
        _statusLabel.Text = "レシピ「" & name & "」を削除しました。"
    End Sub

    Private Sub OnSaveJson(sender As Object, e As EventArgs)
        Using dlg As New SaveFileDialog With {.Filter = "レシピ集JSON (*.json)|*.json", .FileName = "recipes.json"}
            If dlg.ShowDialog() <> DialogResult.OK Then Return
            _book.Name = _bookNameBox.Text.Trim()
            RecipeJson.SaveToFile(_book, dlg.FileName)
            _statusLabel.Text = "JSONへ保存しました: " & dlg.FileName
        End Using
    End Sub

    Private Sub OnLoadJson(sender As Object, e As EventArgs)
        Using dlg As New OpenFileDialog With {.Filter = "レシピ集JSON (*.json)|*.json"}
            If dlg.ShowDialog() <> DialogResult.OK Then Return
            Try
                _book = RecipeJson.LoadFromFile(dlg.FileName)
                _bookNameBox.Text = _book.Name
                RefreshRecipeList()
                ClearEditor()
                _statusLabel.Text = "JSONを読み込みました(" & _book.Recipes.Count & "件): " & dlg.FileName
            Catch ex As Exception
                MessageBox.Show("読み込みに失敗しました。" & vbLf & ex.Message, "エラー",
                                MessageBoxButtons.OK, MessageBoxIcon.Error)
            End Try
        End Using
    End Sub

    Private Sub OnLoadSample(sender As Object, e As EventArgs)
        _book = TestDataFactory.SampleBook()
        _bookNameBox.Text = _book.Name
        RefreshRecipeList()
        ClearEditor()
        _statusLabel.Text = "サンプルレシピに戻しました。"
    End Sub

    Private Sub OnCalculate(sender As Object, e As EventArgs)
        Try
            Dim targetName = _targetBox.Text.Trim()
            If targetName = "" Then Throw New ArgumentException("作りたい物を入力してください。")
            Dim targets As New List(Of TargetRequest) From {
                New TargetRequest(targetName, CDbl(_targetQtyBox.Value))}
            Dim inventory As New Dictionary(Of String, Double)()
            For Each p In Calculator.ParseNameQtyLines(_inventoryBox.Text)
                inventory(p.Name) = p.Qty
            Next
            Dim result = Calculator.Expand(_book, targets, inventory)
            _grid.Rows.Clear()
            For Each l In result.Lines
                _grid.Rows.Add(l.Name,
                               If(l.IsTarget, "目標", If(l.IsCraftable, "中間素材", "原材料")),
                               NumFmt.Fmt(l.Needed), NumFmt.Fmt(l.Owned),
                               NumFmt.Fmt(l.Shortage),
                               If(l.IsCraftable, l.Crafts.ToString(), "-"),
                               NumFmt.Fmt(l.Surplus))
            Next
            _lastText = Calculator.ToText(_book, targets, result)
            Dim rawCount = result.RawMaterials().Count
            _statusLabel.Text = "逆算完了: 原材料" & rawCount & "種類。「結果をコピー」で素材一覧をコピーできます。"
        Catch ex As Exception
            MessageBox.Show(ex.Message, "逆算エラー", MessageBoxButtons.OK, MessageBoxIcon.Warning)
        End Try
    End Sub

    Private Sub OnCopy(sender As Object, e As EventArgs)
        If _lastText = "" Then
            MessageBox.Show("先に逆算してください。", "確認", MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Clipboard.SetText(_lastText)
        _statusLabel.Text = "素材一覧をクリップボードへコピーしました。"
    End Sub

    ' デモ画面撮影用: サンプルで逆算済みの状態にする
    Public Sub LoadDemo()
        _book = TestDataFactory.SampleBook()
        _bookNameBox.Text = _book.Name
        RefreshRecipeList()
        _recipeList.SelectedIndex = 2
        _targetBox.Text = "木のつるはし"
        _targetQtyBox.Value = 4
        _inventoryBox.Text = "原木 1"
        OnCalculate(Me, EventArgs.Empty)
    End Sub
End Class
