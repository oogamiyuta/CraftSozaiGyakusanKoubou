Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Text

' --selftest: 逆算エンジンの受け入れ基準を機械判定する
Public Module SelfTestRunner
    Private _pass As Integer
    Private _fail As Integer
    Private ReadOnly _lines As New List(Of String)()

    Private Sub Check(name As String, ok As Boolean, detail As String)
        If ok Then _pass += 1 Else _fail += 1
        _lines.Add(If(ok, "PASS", "FAIL") & ": " & name & If(detail = "", "", " (" & detail & ")"))
    End Sub

    Private Function Eq(a As Double, b As Double) As Boolean
        Return Math.Abs(a - b) < 0.000001
    End Function

    Public Function Run(outDir As String) As Integer
        _pass = 0 : _fail = 0 : _lines.Clear()
        Try
            Dim book = TestDataFactory.SampleBook()

            ' 1. 単純展開: 木のつるはし1個 -> 板材3+棒2(棒製作1回で板材2) -> 板材合計5 -> 原木2
            Dim r1 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("木のつるはし", 1)},
                                       TestDataFactory.EmptyInventory())
            Check("単純展開: 原木2個", r1.Find("原木") IsNot Nothing AndAlso Eq(r1.Find("原木").Needed, 2),
                  If(r1.Find("原木") Is Nothing, "原木なし", NumFmt.Fmt(r1.Find("原木").Needed)))
            Check("単純展開: 板材は合算5個・製作2回・余り3個",
                  Eq(r1.Find("板材").Needed, 5) AndAlso r1.Find("板材").Crafts = 2 AndAlso Eq(r1.Find("板材").Surplus, 3), "")
            Check("単純展開: 棒は必要2個・製作1回・余り2個",
                  Eq(r1.Find("棒").Needed, 2) AndAlso r1.Find("棒").Crafts = 1 AndAlso Eq(r1.Find("棒").Surplus, 2), "")

            ' 2. 端数切り上げと余り: 板材5個 -> 製作2回・原木2個・余り3個
            Dim r2 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("板材", 5)},
                                       TestDataFactory.EmptyInventory())
            Check("端数切り上げ: 板材5個で原木2個・余り3個",
                  Eq(r2.Find("原木").Needed, 2) AndAlso Eq(r2.Find("板材").Surplus, 3) AndAlso r2.Find("板材").Crafts = 2, "")

            ' 3. 合算後切り上げ: つるはし2個 -> 板材6+棒4分2=8個 -> 製作2回・原木2個・余り0
            Dim r3 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("木のつるはし", 2)},
                                       TestDataFactory.EmptyInventory())
            Check("合算後切り上げ: つるはし2個で板材8個・原木2個・余り0",
                  Eq(r3.Find("板材").Needed, 8) AndAlso Eq(r3.Find("原木").Needed, 2) AndAlso Eq(r3.Find("板材").Surplus, 0), "")

            ' 4. 所持数差し引き
            Dim inv1 As New Dictionary(Of String, Double) From {{"原木", 1}}
            Dim r4 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("板材", 5)}, inv1)
            Check("所持差し引き(原材料): 原木必要2・所持1・不足1",
                  Eq(r4.Find("原木").Shortage, 1) AndAlso Eq(r4.Find("原木").Owned, 1), "")
            Dim inv2 As New Dictionary(Of String, Double) From {{"板材", 3}}
            Dim r5 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("板材", 5)}, inv2)
            Check("所持差し引き(中間素材): 板材所持3なら製作1回・原木1個",
                  r5.Find("板材").Crafts = 1 AndAlso Eq(r5.Find("原木").Needed, 1), "")
            Dim inv3 As New Dictionary(Of String, Double) From {{"板材", 10}}
            Dim r6 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("板材", 5)}, inv3)
            Check("所持で足りる: 製作0回・原材料なし・余り5個",
                  r6.Find("板材").Crafts = 0 AndAlso r6.Find("原木") Is Nothing AndAlso Eq(r6.Find("板材").Surplus, 5), "")

            ' 5. 循環検出
            Dim cycleBook As New RecipeBook()
            cycleBook.Recipes.Add(New Recipe("A", 1, 0, New Ingredient("B", 1)))
            cycleBook.Recipes.Add(New Recipe("B", 1, 0, New Ingredient("A", 1)))
            Dim cycleMsg = ""
            Try
                Calculator.Expand(cycleBook, New List(Of TargetRequest) From {New TargetRequest("A", 1)},
                                  TestDataFactory.EmptyInventory())
            Catch ex As InvalidOperationException
                cycleMsg = ex.Message
            End Try
            Check("循環検出(A->B->A)", cycleMsg.Contains("循環") AndAlso cycleMsg.Contains("A -> B -> A"), cycleMsg)
            Dim selfBook As New RecipeBook()
            selfBook.Recipes.Add(New Recipe("C", 1, 0, New Ingredient("C", 1)))
            Check("循環検出(自己循環C->C)", Calculator.FindCycle(selfBook) = "C -> C", Calculator.FindCycle(selfBook))
            Check("循環なしは空", Calculator.FindCycle(book) = "", "")

            ' 6. 存在しない素材・目標は原材料扱い
            Dim r7 = Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("謎の鉱石", 3)},
                                       TestDataFactory.EmptyInventory())
            Check("レシピのない目標は原材料(必要3・不足3)",
                  Not r7.Find("謎の鉱石").IsCraftable AndAlso Eq(r7.Find("謎の鉱石").Shortage, 3), "")
            Dim unknownBook As New RecipeBook()
            unknownBook.Recipes.Add(New Recipe("魔法の杖", 1, 0, New Ingredient("星の砂", 2)))
            Dim r8 = Calculator.Expand(unknownBook, New List(Of TargetRequest) From {New TargetRequest("魔法の杖", 2)},
                                       TestDataFactory.EmptyInventory())
            Check("レシピのない素材は原材料(星の砂4個)",
                  Not r8.Find("星の砂").IsCraftable AndAlso Eq(r8.Find("星の砂").Needed, 4), "")

            ' 7. JSONラウンドトリップ
            Dim jsonBook As New RecipeBook With {.Name = "テスト集"}
            jsonBook.Recipes.Add(New Recipe("鉄板", 1, 3.2, New Ingredient("鉄鉱石", 1)))
            jsonBook.Recipes.Add(New Recipe("歯車", 1, 0.5, New Ingredient("鉄板", 2)))
            Dim json = RecipeJson.ToJson(jsonBook)
            Dim back = RecipeJson.FromJson(json)
            Check("JSONラウンドトリップ: 名前と件数", back.Name = "テスト集" AndAlso back.Recipes.Count = 2, "")
            Check("JSONラウンドトリップ: 個数・製作時間・素材",
                  Eq(back.Find("鉄板").CraftSeconds, 3.2) AndAlso Eq(back.Find("歯車").Ingredients(0).Qty, 2) AndAlso
                  back.Find("歯車").Ingredients(0).Name = "鉄板", "")
            Check("JSONラウンドトリップ: 再出力が一致", RecipeJson.ToJson(back) = json, "")

            ' 8. 入力検証
            Dim badBook As New RecipeBook()
            badBook.Recipes.Add(New Recipe("", 1, 0, New Ingredient("原木", 1)))
            badBook.Recipes.Add(New Recipe("板材", 0, 0, New Ingredient("原木", 1)))
            badBook.Recipes.Add(New Recipe("棒", 4, 0, New Ingredient("板材", 0)))
            badBook.Recipes.Add(New Recipe("棒", 4, 0, New Ingredient("板材", 2)))
            Dim errs = badBook.Validate()
            Check("入力検証: 空名・個数0・素材0・重複を検出", errs.Count >= 4, errs.Count & "件")
            Dim targetErr = False
            Try
                Calculator.Expand(book, New List(Of TargetRequest) From {New TargetRequest("板材", 0)},
                                  TestDataFactory.EmptyInventory())
            Catch ex As ArgumentException
                targetErr = True
            End Try
            Check("入力検証: 目標個数0はエラー", targetErr, "")

            ' 9. 結果テキストと入力行解析
            Dim text = Calculator.ToText(book, New List(Of TargetRequest) From {New TargetRequest("木のつるはし", 1)}, r1)
            Check("結果テキスト: 原材料と不足と余りを含む",
                  text.Contains("原木") AndAlso text.Contains("不足2個") AndAlso text.Contains("余り3個"), "")
            Dim parsed = Calculator.ParseNameQtyLines("板材 5" & vbLf & "棒x4" & vbLf & "原木,2" & vbLf & "板材 1")
            Check("入力行解析: 3件に合算(板材6・棒4・原木2)",
                  parsed.Count = 3 AndAlso Eq(parsed(0).Qty, 6) AndAlso Eq(parsed(1).Qty, 4) AndAlso Eq(parsed(2).Qty, 2),
                  parsed.Count & "件")
            ' 自社広告バナー: 項目検証
            Dim adItems = HouseAds.CommonItems()
            Check("自社広告: 共通項目が1件以上", adItems.Count >= 1, adItems.Count & "件")
            Check("自社広告: 全項目がhttpsで文面あり", HouseAds.Validate(adItems).Count = 0,
                  String.Join(";", HouseAds.Validate(adItems)))
            Check("自社広告: 空リストはエラー",
                  HouseAds.Validate(New List(Of HouseAdItem)()).Count = 1, "")
            Check("自社広告: http URLはエラー",
                  HouseAds.Validate(New List(Of HouseAdItem) From {
                      New HouseAdItem("x", "http://example.com/")}).Count = 1, "")
        Catch ex As Exception
            Check("例外なし", False, ex.Message)
        End Try

        _lines.Insert(0, "クラフト素材逆算工房(無料版) selftest: " & _pass & "/" & (_pass + _fail) & " 合格")
        Try
            Directory.CreateDirectory(outDir)
            File.WriteAllLines(Path.Combine(outDir, "selftest-report.txt"), _lines, New UTF8Encoding(False))
        Catch
            ' レポート保存失敗でも終了コードで合否を返す
        End Try
        For Each line In _lines
            Console.WriteLine(line)
        Next
        Return If(_fail = 0, 0, 1)
    End Function
End Module
