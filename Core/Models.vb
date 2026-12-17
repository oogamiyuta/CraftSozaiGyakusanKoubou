Imports System
Imports System.Collections.Generic
Imports System.Globalization

' クラフト素材逆算工房: レシピと逆算結果のモデル
Public Class Ingredient
    Public Property Name As String = ""
    ' 1回の製作で必要な個数
    Public Property Qty As Double
    Public Sub New()
    End Sub
    Public Sub New(name As String, qty As Double)
        Me.Name = name
        Me.Qty = qty
    End Sub
End Class

Public Class Recipe
    ' 成果物の名前
    Public Property Output As String = ""
    ' 1回の製作でできる個数
    Public Property YieldPerCraft As Double = 1
    ' 1回の製作時間(秒)。0は未設定
    Public Property CraftSeconds As Double = 0
    Public Property Ingredients As New List(Of Ingredient)()
    Public Sub New()
    End Sub
    Public Sub New(output As String, yieldPerCraft As Double, craftSeconds As Double, ParamArray ingredients As Ingredient())
        Me.Output = output
        Me.YieldPerCraft = yieldPerCraft
        Me.CraftSeconds = craftSeconds
        Me.Ingredients.AddRange(ingredients)
    End Sub
End Class

Public Class RecipeBook
    Public Property Name As String = "レシピ集"
    Public Property Recipes As New List(Of Recipe)()

    Public Function Find(output As String) As Recipe
        For Each r In Recipes
            If String.Equals(r.Output, output, StringComparison.Ordinal) Then Return r
        Next
        Return Nothing
    End Function

    ' 入力検証。問題があれば日本語メッセージの一覧を返す(空なら正常)
    Public Function Validate() As List(Of String)
        Dim errors As New List(Of String)()
        Dim seen As New HashSet(Of String)(StringComparer.Ordinal)
        For Each r In Recipes
            If String.IsNullOrWhiteSpace(r.Output) Then
                errors.Add("成果物名が空のレシピがあります。")
                Continue For
            End If
            If Not seen.Add(r.Output.Trim()) Then
                errors.Add("成果物「" & r.Output & "」が重複登録されています。")
            End If
            If r.YieldPerCraft <= 0 Then
                errors.Add("「" & r.Output & "」のできる個数は1以上にしてください。")
            End If
            If r.CraftSeconds < 0 Then
                errors.Add("「" & r.Output & "」の製作時間は0以上にしてください。")
            End If
            If r.Ingredients.Count = 0 Then
                errors.Add("「" & r.Output & "」に素材が登録されていません。")
            End If
            For Each ing In r.Ingredients
                If String.IsNullOrWhiteSpace(ing.Name) Then
                    errors.Add("「" & r.Output & "」に名前が空の素材があります。")
                ElseIf ing.Qty <= 0 Then
                    errors.Add("「" & r.Output & "」の素材「" & ing.Name & "」の個数は1以上にしてください。")
                End If
            Next
        Next
        Return errors
    End Function
End Class

' 逆算の目標(作りたい物と個数)
Public Class TargetRequest
    Public Property Name As String = ""
    Public Property Qty As Double
    Public Sub New()
    End Sub
    Public Sub New(name As String, qty As Double)
        Me.Name = name
        Me.Qty = qty
    End Sub
End Class

' 逆算結果の1行(アイテムごと)
Public Class CalcLine
    Public Property Name As String = ""
    ' レシピがあるか(Falseなら原材料)
    Public Property IsCraftable As Boolean
    ' 目標として直接指定されたか
    Public Property IsTarget As Boolean
    ' 合算後の必要数
    Public Property Needed As Double
    ' 所持数(入力値)
    Public Property Owned As Double
    ' 製作回数(原材料は0)
    Public Property Crafts As Long
    ' 余り(製作で余る分。所持が余る場合はその分も含む)
    Public Property Surplus As Double
    ' 不足分(原材料: 必要数-所持数。中間素材は製作で賄うため通常0)
    Public Property Shortage As Double
    ' 原材料までの深さ(原材料=0)
    Public Property Depth As Integer
End Class

Public Class CalcResult
    Public Property Lines As New List(Of CalcLine)()
    Public Function Find(name As String) As CalcLine
        For Each l In Lines
            If String.Equals(l.Name, name, StringComparison.Ordinal) Then Return l
        Next
        Return Nothing
    End Function
    Public Function RawMaterials() As List(Of CalcLine)
        Dim list As New List(Of CalcLine)()
        For Each l In Lines
            If Not l.IsCraftable Then list.Add(l)
        Next
        Return list
    End Function
End Class

Public Module NumFmt
    ' 個数の表示(整数なら整数、小数なら末尾0を落とす)
    Public Function Fmt(value As Double) As String
        If Math.Abs(value - Math.Round(value)) < 0.0000001 Then
            Return CLng(Math.Round(value)).ToString(CultureInfo.InvariantCulture)
        End If
        Return value.ToString("0.###", CultureInfo.InvariantCulture)
    End Function
End Module
