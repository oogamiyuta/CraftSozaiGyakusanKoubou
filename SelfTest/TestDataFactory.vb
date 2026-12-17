Imports System.Collections.Generic

' selftestとデモ表示で共通のサンプルレシピ(架空の一般的なクラフト例)
Public Module TestDataFactory
    Public Function SampleBook() As RecipeBook
        Dim book As New RecipeBook With {.Name = "サンプル(木材系)"}
        book.Recipes.Add(New Recipe("板材", 4, 0, New Ingredient("原木", 1)))
        book.Recipes.Add(New Recipe("棒", 4, 0, New Ingredient("板材", 2)))
        book.Recipes.Add(New Recipe("木のつるはし", 1, 0,
                                    New Ingredient("板材", 3), New Ingredient("棒", 2)))
        book.Recipes.Add(New Recipe("作業台", 1, 0, New Ingredient("板材", 4)))
        book.Recipes.Add(New Recipe("木のドア", 3, 0, New Ingredient("板材", 6)))
        Return book
    End Function

    Public Function EmptyInventory() As Dictionary(Of String, Double)
        Return New Dictionary(Of String, Double)()
    End Function
End Module
