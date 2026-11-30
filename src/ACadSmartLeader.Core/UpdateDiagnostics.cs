using System;
using System.Collections.Generic;
using System.Linq;
using AcadPaletteSetXData.Core;

namespace ACadSmartLeader.Core;

internal static class UpdateDiagnostics
{
    public static string Quote(string? text) => text == null ? "null" : new JsonString(text).ToCompactJson();

    private static string Value(object? value) => Quote(value == null ? null : XDataV2.FormatValue(value));

    public static IEnumerable<string> Source(EntityDataSnapshot snapshot, ObjectValues source)
    {
        var palette = snapshot.XData.SkipWhile(value => value.TypeCode != 1001 ||
            !string.Equals(value.Value as string, DrawingNames.RegApp, StringComparison.OrdinalIgnoreCase));
        yield return "XDATA " + source.Format + " [" + string.Join(", ", palette.Take(1)
            .Concat(palette.Skip(1).TakeWhile(value => value.TypeCode != 1001))
            .Select(value => value.TypeCode + "=" + Value(value.Value))) + "]";
        var props = snapshot.EntityProperties;
        yield return "Атрибуты [" + string.Join(", ", props.Attributes.Select(pair => Quote(pair.Key) + "=" + Quote(pair.Value))) + "]" +
            ", geomLength=" + Value(props.Length) + ", geomSquare=" + Value(props.Area);
        if (snapshot.Warning != null) yield return "Чтение: " + Quote(snapshot.Warning);
        foreach (var warning in source.Warnings) yield return "XDATA: " + Quote(warning);
    }

    public static IEnumerable<string> Formulas(LabelEvaluator evaluator, ObjectCalculation calculation, LabelRule rule)
    {
        var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var shelf in new[] { (Name: "TOP", Format: rule.Top), (Name: "BOTTOM", Format: rule.Bottom) })
        {
            if (shelf.Format.Length == 0)
            {
                yield return shelf.Name + " отключена.";
                continue;
            }
            if (calculation.Source.Format == XDataFormat.None)
            {
                yield return shelf.Name + " Формула=" + Quote(shelf.Format) + ", XDATA отсутствует.";
                continue;
            }
            var root = evaluator.ShelfResult(calculation, shelf.Format);
            yield return Describe(shelf.Name, root);
            var pending = new Queue<string>(root.Formula.References);
            while (pending.Count != 0)
            {
                var id = pending.Dequeue();
                var result = calculation.Find(id);
                if (result == null || !shown.Add(id)) continue;
                yield return Describe(result.Id, result);
                foreach (var dependency in result.Formula.References) pending.Enqueue(dependency);
            }
        }

        string Describe(string name, CalculatedValue result)
        {
            var inputs = result.Formula.Fragments.Where(fragment => fragment.Reference != null).Select(fragment =>
            {
                var input = LabelEvaluator.ReferenceValue(calculation, fragment);
                var text = Value(input);
                if (!fragment.IsExplicitEntityProperty && calculation.Schema.Parameters.TryGetValue(fragment.Reference!, out var parameter) &&
                    (string.Equals(parameter.Type, "Enum", StringComparison.OrdinalIgnoreCase) || !result.Formula.IsExpression))
                    text = Quote(ObjectCalculation.FormatValue(calculation.Schema, parameter, input, fragment.UseKey, evaluator.Culture));
                return FormulaSet.Reference(fragment) + "=" + text;
            });
            return name + " Формула=" + Quote(result.Formula.Parameter.Format) + ", входы [" + string.Join(", ", inputs) +
                "], CalculatedString=" + Quote(result.Text) + ", ошибка=" + Quote(result.Error);
        }
    }
}
