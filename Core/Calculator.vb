Imports System
Imports System.Collections.Generic
Imports System.Text

' 逆算エンジン: 需要を合算してから切り上げることで、端数の余りを再利用する。
' 例: 板材(原木1個で4個)が5個必要 -> 製作2回・原木2個・余り3個。
' 複数の需要(複数目標・複数工程)で同じ素材が要る場合も、合算後の1回だけ切り上げる。
Public Module Calculator

Private Const Eps As Double = 0.000000001

' 循環レシピ検出。循環があれば経路(例: A -> B -> A)を返し、なければ空文字。
Public Function FindCycle(book As RecipeBook) As String
Dim state As New Dictionary(Of String, Integer)(StringComparer.Ordinal) ' 0=未訪問 1=探索中 2=完了
Dim stack As New List(Of String)()
For Each r In book.Recipes
Dim found = Visit(r.Output, book, state, stack)
If found <> "" Then Return found
Next
Return ""
End Function

Private Function Visit(name As String, book As RecipeBook,
state As Dictionary(Of String, Integer), stack As List(Of String)) As String
Dim s As Integer = 0
state.TryGetValue(name, s)
If s = 2 Then Return ""
If s = 1 Then
Dim idx = stack.IndexOf(name)
Dim cycle As New List(Of String)()
For i = idx To stack.Count - 1
cycle.Add(stack(i))
Next
cycle.Add(name)
Return String.Join(" -> ", cycle)
End If
Dim recipe = book.Find(name)
If recipe Is Nothing Then
state(name) = 2
Return ""
End If
state(name) = 1
stack.Add(name)
For Each ing In recipe.Ingredients
Dim found = Visit(ing.Name, book, state, stack)
If found <> "" Then Return found
Next
stack.RemoveAt(stack.Count - 1)
state(name) = 2
Return ""
End Function

' 原材料までの深さ(原材料=0)。循環がある場合は例外。
Public Function DepthOf(name As String, book As RecipeBook, memo As Dictionary(Of String, Integer)) As Integer
Dim cached As Integer
If memo.TryGetValue(name, cached) Then Return cached
Dim recipe = book.Find(name)
If recipe Is Nothing Then
memo(name) = 0
Return 0
End If
memo(name) = 0 ' 循環時の無限再帰防止(循環は事前に検出する)
Dim depth = 0
For Each ing In recipe.Ingredients
depth = Math.Max(depth, DepthOf(ing.Name, book, memo) + 1)
Next
memo(name) = depth
Return depth
End Function

' 逆算本体。targets=目標一覧、inventory=所持数(名前->個数)。
' レシピのない素材・目標は原材料として計上する。
Public Function Expand(book As RecipeBook, targets As List(Of TargetRequest),
inventory As Dictionary(Of String, Double)) As CalcResult
Dim errors = book.Validate()
If errors.Count > 0 Then Throw New ArgumentException(String.Join(vbLf, errors))
If targets Is Nothing OrElse targets.Count = 0 Then
Throw New ArgumentException("目標を1件以上指定してください。")
End If
For Each t In targets
If String.IsNullOrWhiteSpace(t.Name) Then Throw New ArgumentException("目標の名前が空です。")
If t.Qty <= 0 Then Throw New ArgumentException("目標「" & t.Name & "」の個数は1以上にしてください。")
Next
Dim cycle = FindCycle(book)
If cycle <> "" Then
Throw New InvalidOperationException("循環レシピを検出しました: " & cycle)
End If
If inventory Is Nothing Then inventory = New Dictionary(Of String, Double)()

' 需要を合算する(目標+展開で増える分)
Dim demand As New Dictionary(Of String, Double)(StringComparer.Ordinal)
Dim targetNames As New HashSet(Of String)(StringComparer.Ordinal)
For Each t In targets
AddDemand(demand, t.Name.Trim(), t.Qty)
targetNames.Add(t.Name.Trim())
Next

' 深い順(目標側から原材料側へ)に処理すると、需要がすべて合算されてから切り上げられる
Dim memo As New Dictionary(Of String, Integer)(StringComparer.Ordinal)
Dim processed As New HashSet(Of String)(StringComparer.Ordinal)
Dim result As New CalcResult()
While processed.Count < demand.Count
' 未処理の中で最も深いものを選ぶ(同深さは名前順で安定させる)
Dim nextName As String = Nothing
Dim nextDepth = -1
For Each name In demand.Keys
If processed.Contains(name) Then Continue For
Dim d = DepthOf(name, book, memo)
If d > nextDepth OrElse (d = nextDepth AndAlso String.CompareOrdinal(name, nextName) < 0) Then
nextName = name
nextDepth = d
End If
Next
If nextName Is Nothing Then Exit While
processed.Add(nextName)

Dim needed = demand(nextName)
Dim owned As Double = 0
inventory.TryGetValue(nextName, owned)
If owned < 0 Then owned = 0
Dim recipe = book.Find(nextName)
Dim line As New CalcLine With {
.Name = nextName,
.IsCraftable = recipe IsNot Nothing,
.IsTarget = targetNames.Contains(nextName),
.Needed = needed,
.Owned = owned,
.Depth = nextDepth
}
If recipe Is Nothing Then
' 原材料: 不足分 = 必要数 - 所持数
line.Shortage = Math.Max(0, needed - owned)
line.Surplus = Math.Max(0, owned - needed)
Else
' 所持分を差し引いてから、合算後の需要で切り上げる
Dim net = Math.Max(0, needed - owned)
Dim crafts As Long = 0
If net > Eps Then
crafts = CLng(Math.Ceiling(net / recipe.YieldPerCraft - Eps))
End If
line.Crafts = crafts
line.Surplus = Math.Max(0, owned - needed) + Math.Max(0, crafts * recipe.YieldPerCraft - net)
line.Shortage = 0
If crafts > 0 Then
For Each ing In recipe.Ingredients
AddDemand(demand, ing.Name, crafts * ing.Qty)
Next
End If
End If
result.Lines.Add(line)
End While

' 表示順: 原材料を先に(深さ昇順)、同深さは名前順
result.Lines.Sort(Function(a, b)
Dim c = a.Depth.CompareTo(b.Depth)
If c <> 0 Then Return c
Return String.CompareOrdinal(a.Name, b.Name)
End Function)
Return result
End Function

Private Sub AddDemand(demand As Dictionary(Of String, Double), name As String, qty As Double)
Dim cur As Double = 0
demand.TryGetValue(name, cur)
demand(name) = cur + qty
End Sub

' コピー用テキスト(素材一覧)
Public Function ToText(book As RecipeBook, targets As List(Of TargetRequest), result As CalcResult) As String
Dim sb As New StringBuilder()
sb.AppendLine("")
For Each t In targets
sb.AppendLine("・" & t.Name & " x " & NumFmt.Fmt(t.Qty))
Next
sb.AppendLine("")
Dim anyRaw = False
For Each l In result.Lines
If l.IsCraftable Then Continue For
anyRaw = True
sb.Append("・" & l.Name & " 必要" & NumFmt.Fmt(l.Needed) & "個")
If l.Owned > 0 Then sb.Append(" / 所持" & NumFmt.Fmt(l.Owned) & "個")
sb.AppendLine(" / 不足" & NumFmt.Fmt(l.Shortage) & "個")
Next
If Not anyRaw Then sb.AppendLine("・なし")
sb.AppendLine("")
Dim anyCraft = False
For Each l In result.Lines
If Not l.IsCraftable Then Continue For
anyCraft = True
sb.Append("・" & l.Name & " 必要" & NumFmt.Fmt(l.Needed) & "個")
If l.Owned > 0 Then sb.Append(" / 所持" & NumFmt.Fmt(l.Owned) & "個")
sb.Append(" / 製作" & l.Crafts & "回")
If l.Surplus > Eps Then sb.Append(" / 余り" & NumFmt.Fmt(l.Surplus) & "個")
sb.AppendLine()
Next
If Not anyCraft Then sb.AppendLine("・なし")
Return sb.ToString().TrimEnd()
End Function

' 「名前 個数」形式の行を解析する(素材入力・所持数入力・目標入力で共通)。
' 区切りは空白・タブ・カンマ・x・× に対応。個数を省略した行は1個扱い。
Public Function ParseNameQtyLines(text As String) As List(Of TargetRequest)
Dim list As New List(Of TargetRequest)()
If String.IsNullOrWhiteSpace(text) Then Return list
For Each rawLine In text.Replace(vbCrLf, vbLf).Split(vbLf)
Dim line = rawLine.Trim()
If line = "" OrElse line.StartsWith("#") Then Continue For
Dim name = line
Dim qty As Double = 1
' 末尾の数値を個数として切り出す
Dim i = line.Length - 1
While i >= 0 AndAlso (Char.IsDigit(line(i)) OrElse line(i) = "."c)
i -= 1
End While
If i < line.Length - 1 AndAlso i >= 0 Then
Dim numText = line.Substring(i + 1)
Dim parsed As Double
If Double.TryParse(numText, Globalization.NumberStyles.Float,
Globalization.CultureInfo.InvariantCulture, parsed) Then
Dim head = line.Substring(0, i + 1).TrimEnd(" "c, ChrW(9), ","c, "x"c, "X"c, "×"c, ":"c, "："c)
If head <> "" Then
name = head.Trim()
qty = parsed
End If
End If
End If
' 同名は合算する
Dim existing As TargetRequest = Nothing
For Each t In list
If String.Equals(t.Name, name, StringComparison.Ordinal) Then existing = t: Exit For
Next
If existing IsNot Nothing Then
existing.Qty += qty
Else
list.Add(New TargetRequest(name, qty))
End If
Next
Return list
End Function
End Module
