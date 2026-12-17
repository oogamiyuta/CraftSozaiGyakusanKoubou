Imports System
Imports System.IO
Imports System.Text
Imports System.Text.Json

' レシピ集のJSON保存・読み込み(標準ライブラリのみ)
Public Module RecipeJson
    Public Function ToJson(book As RecipeBook) As String
        Using ms As New MemoryStream()
            Using writer As New Utf8JsonWriter(ms, New JsonWriterOptions With {.Indented = True})
                writer.WriteStartObject()
                writer.WriteNumber("version", 1)
                writer.WriteString("name", book.Name)
                writer.WriteStartArray("recipes")
                For Each r In book.Recipes
                    writer.WriteStartObject()
                    writer.WriteString("output", r.Output)
                    writer.WriteNumber("yield", r.YieldPerCraft)
                    writer.WriteNumber("craftSeconds", r.CraftSeconds)
                    writer.WriteStartArray("ingredients")
                    For Each ing In r.Ingredients
                        writer.WriteStartObject()
                        writer.WriteString("name", ing.Name)
                        writer.WriteNumber("qty", ing.Qty)
                        writer.WriteEndObject()
                    Next
                    writer.WriteEndArray()
                    writer.WriteEndObject()
                Next
                writer.WriteEndArray()
                writer.WriteEndObject()
            End Using
            Return Encoding.UTF8.GetString(ms.ToArray())
        End Using
    End Function

    Public Function FromJson(json As String) As RecipeBook
        Dim book As New RecipeBook()
        Using doc = JsonDocument.Parse(json)
            Dim root = doc.RootElement
            Dim nameEl As JsonElement
            If root.TryGetProperty("name", nameEl) AndAlso nameEl.ValueKind = JsonValueKind.String Then
                book.Name = nameEl.GetString()
            End If
            Dim recipesEl As JsonElement
            If Not root.TryGetProperty("recipes", recipesEl) OrElse recipesEl.ValueKind <> JsonValueKind.Array Then
                Throw New FormatException("レシピ集JSONの形式が正しくありません(recipesがありません)。")
            End If
            For Each rEl In recipesEl.EnumerateArray()
                Dim r As New Recipe()
                Dim el As JsonElement
                If rEl.TryGetProperty("output", el) Then r.Output = el.GetString()
                If rEl.TryGetProperty("yield", el) Then r.YieldPerCraft = el.GetDouble()
                If rEl.TryGetProperty("craftSeconds", el) Then r.CraftSeconds = el.GetDouble()
                Dim ingsEl As JsonElement
                If rEl.TryGetProperty("ingredients", ingsEl) AndAlso ingsEl.ValueKind = JsonValueKind.Array Then
                    For Each iEl In ingsEl.EnumerateArray()
                        Dim ing As New Ingredient()
                        If iEl.TryGetProperty("name", el) Then ing.Name = el.GetString()
                        If iEl.TryGetProperty("qty", el) Then ing.Qty = el.GetDouble()
                        r.Ingredients.Add(ing)
                    Next
                End If
                book.Recipes.Add(r)
            Next
        End Using
        Return book
    End Function

    Public Sub SaveToFile(book As RecipeBook, path As String)
        File.WriteAllText(path, ToJson(book), New UTF8Encoding(False))
    End Sub

    Public Function LoadFromFile(path As String) As RecipeBook
        Return FromJson(File.ReadAllText(path, Encoding.UTF8))
    End Function
End Module
