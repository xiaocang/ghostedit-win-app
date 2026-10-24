using System.Windows.Automation;
using System.Windows;

namespace GhostEdit.App.Platform;

public enum SelectionReadStatus { Success, NoSelection, Unavailable }

public sealed record SelectionAnchor(double Left, double Top, double Right, double Bottom);
public sealed record SelectedText(string Text, SelectionAnchor? Anchor);
public sealed record SelectionReadResult(SelectionReadStatus Status, SelectedText? Selection, string? Error = null);

/// <summary>Reads an explicit selection through generic UI Automation TextPattern only.</summary>
public static class SelectionReader
{
    public static SelectionReadResult ReadFocusedSelection()
    {
        try
        {
            var element = AutomationElement.FocusedElement;
            for (var depth = 0; element is not null && depth < 12; depth++)
            {
                if (element.TryGetCurrentPattern(TextPattern.Pattern, out var raw) && raw is TextPattern textPattern)
                {
                    var ranges = textPattern.GetSelection();
                    if (ranges.Length == 0) return new SelectionReadResult(SelectionReadStatus.NoSelection, null);

                    var text = string.Join("", ranges.Select(range => range.GetText(-1)));
                    if (string.IsNullOrEmpty(text))
                        return new SelectionReadResult(SelectionReadStatus.NoSelection, null);

                    var rects = ranges.SelectMany(range => range.GetBoundingRectangles())
                        .Where(rect => rect.Width > 0 && rect.Height > 0).ToArray();
                    SelectionAnchor? anchor = null;
                    if (rects.Length > 0)
                    {
                        var bounds = rects.Aggregate(Rect.Empty, (current, rect) => current.IsEmpty ? rect : Rect.Union(current, rect));
                        anchor = new SelectionAnchor(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                    }
                    return new SelectionReadResult(SelectionReadStatus.Success,
                        new SelectedText(text, anchor));
                }
                element = TreeWalker.ControlViewWalker.GetParent(element);
            }
            return new SelectionReadResult(SelectionReadStatus.NoSelection, null);
        }
        catch (ElementNotAvailableException)
        {
            return new SelectionReadResult(SelectionReadStatus.Unavailable, null,
                "The selected text is no longer available. Select it again and retry.");
        }
        catch (InvalidOperationException)
        {
            return new SelectionReadResult(SelectionReadStatus.Unavailable, null,
                "The selected text could not be read from this control.");
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return new SelectionReadResult(SelectionReadStatus.Unavailable, null,
                "The selected text could not be read from this control.");
        }
    }
}
