using System.Windows;
using System.Windows.Input;

namespace WeatherApp.Behaviors;

/// <summary>
/// Stops an element reacting to the right mouse button. A list item selects itself on a right-button
/// press as well as a left one; set <c>IgnoreRightClick.IsEnabled</c> on the item so only a left
/// click selects it.
/// </summary>
public static class IgnoreRightClick
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(IgnoreRightClick), new PropertyMetadata(false, OnIsEnabledChanged));

    public static bool GetIsEnabled(UIElement element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(UIElement element, bool value) => element.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(DependencyObject target, DependencyPropertyChangedEventArgs change)
    {
        if (target is not UIElement element)
        {
            return;
        }

        element.PreviewMouseRightButtonDown -= HandleRightButton;
        element.PreviewMouseRightButtonUp -= HandleRightButton;
        if (change.NewValue is true)
        {
            element.PreviewMouseRightButtonDown += HandleRightButton;
            element.PreviewMouseRightButtonUp += HandleRightButton;
        }
    }

    // Handling the preview event also marks the matching bubbling event handled, so the item's own
    // right-button handling (which selects it) never runs.
    private static void HandleRightButton(object sender, MouseButtonEventArgs e) => e.Handled = true;
}
