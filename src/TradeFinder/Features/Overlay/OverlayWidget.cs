using Avalonia.Controls;
using Avalonia.Media;
using TradeFinder.Shared;

namespace TradeFinder.Features.Overlay;

internal sealed class OverlayWidget
{
    private readonly TextBlock title;
    private readonly TextBlock body;
    public Border View { get; }
    public string? Text { get => body.Text; set => body.Text = value; }

    public OverlayWidget(string id, Widget settings, Func<string, IBrush> brush)
    {
        title = new TextBlock
        {
            Text = OverlayWindow.Labels[id].ToUpperInvariant(),
            FontWeight = FontWeight.SemiBold, LetterSpacing = 1,
            Foreground = brush("OverlayTitle"), TextWrapping = TextWrapping.Wrap
        };
        body = new TextBlock { Foreground = brush("OverlayText"), TextWrapping = TextWrapping.Wrap };
        View = new Border
        {
            Tag = id,
            Padding = new(16, 12),
            Width = 308,
            CornerRadius = new(10),
            Background = brush("OverlayBackground"),
            BorderThickness = new(1),
            BorderBrush = brush("OverlayBorder"),
            Child = new StackPanel { Spacing = 6, Children = { title, body } }
        };
        ApplySizes(settings);
    }

    public void ApplySizes(Widget settings)
    {
        title.FontSize = 11 * settings.TitleScale / 100;
        body.FontSize = 14 * settings.TextScale / 100;
    }
}
