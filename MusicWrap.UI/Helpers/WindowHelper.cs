using Microsoft.Extensions.Options;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MusicWrap.UI.Helpers
{
    public class WindowHelper
    {
        public static bool? LauchFromParent(Window parent, Window child, bool isDialog = false)
        {
            if (parent is null || child is null) return null;

            child.Owner = parent;
            child.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            child.Closed += (s, e) =>
            {
                if (child is IDisposable disposable)
                    disposable.Dispose();
                parent.Activate();
            };
            if (isDialog)
            {
                return child.ShowDialog();
            }
            else
            {
                child.Show();
                return null;
            }
        }

        public static bool IsTextInputFocused()
        {
            var focusedElement = Keyboard.FocusedElement;
            return focusedElement is System.Windows.Controls.TextBox ||
                   focusedElement is System.Windows.Controls.PasswordBox ||
                   focusedElement is System.Windows.Controls.RichTextBox ||
                   focusedElement is System.Windows.Controls.Primitives.TextBoxBase;
        }

        public static async Task<bool> ShowOverlayModalAsync(FrameworkElement source, Func<ModalSession, FrameworkElement> createContent, ModalOptions? options = null)
        {
            options ??= new ModalOptions();

            ValidateOptions(options);

            var window = Window.GetWindow(source) ?? throw new InvalidOperationException("Source element is not part of a window.");

            if (ReferenceEquals((window.Content as Grid)?.Tag, ModalHostMarker))
                throw new InvalidOperationException("There is already an active modal overlay in this window.");

            object? originalContent = null;
            Grid? host = null;
            Grid? overlay = null;
            Border? surface = null;
            FrameworkElement? content = null;
            Visibility previousVisibility = Visibility.Visible;
            bool mounted = false, closed = false, hostInstalled = false;
            var completion = new TaskCompletionSource<bool>();

            void RestoreWindow()
            {
                if (host == null || !hostInstalled) return;
                if (ReferenceEquals(window.Content, host)) window.Content = null;
                host.Children.Clear();
                window.Content = originalContent;
                hostInstalled = false;
            }

            void Close(bool result)
            {
                if (closed || !mounted) return;
                closed = true;

                overlay!.MouseDown -= OnOverlayMouseDown;
                window.PreviewKeyDown -= OnPreviewKeyDown;
                window.Closed -= OnWindowClosed;

                overlay!.Children.Remove(surface!);
                surface!.Child = null;
                content!.Visibility = previousVisibility;
                RestoreWindow();
                completion.TrySetResult(result);
            }

            void OnOverlayMouseDown(object sender, MouseButtonEventArgs e)
            {
                if (options.CloseOnOverlayClick && ReferenceEquals(e.OriginalSource, overlay))
                    Close(false);
            }

            void OnPreviewKeyDown(object sender, KeyEventArgs e)
            {
                if (options.CloseOnEscape && e.Key == Key.Escape) Close(false);
            }

            void OnWindowClosed(object? sender, EventArgs e) => Close(false);

            var session = new ModalSession(Close);
            content = createContent(session)
                ?? throw new InvalidOperationException("createContent devolvió null");
            DetachFromParent(content);
            previousVisibility = content.Visibility;

            try
            {
                originalContent = window.Content;
                window.Content = null;

                host = new Grid { Tag = ModalHostMarker };
                hostInstalled = true;

                if (originalContent is UIElement originalElement)
                    host.Children.Add(originalElement);
                else if (originalContent != null)
                    host.Children.Add(new ContentPresenter { Content = originalContent });

                window.Content = host;

                overlay = new Grid();
                overlay.SetResourceReference(Grid.BackgroundProperty, "BackgroundSmoke");

                surface = CreateSurface(content, options);
                content.Visibility = Visibility.Visible;
                overlay.Children.Add(surface);
                host.Children.Add(overlay);

                overlay.MouseDown += OnOverlayMouseDown;
                window.PreviewKeyDown += OnPreviewKeyDown;
                window.Closed += OnWindowClosed;
                mounted = true;
            }
            catch
            {
                if (overlay != null && surface != null)
                {
                    overlay.Children.Remove(surface);
                    surface.Child = null;
                }
                DetachFromParent(content);
                content.Visibility = previousVisibility;
                RestoreWindow();
                throw;
            }

            return await completion.Task;
        }

        #region Internal
        private static readonly object ModalHostMarker = new object();
        private static void ValidateOptions(ModalOptions options)
        {
            if (options.MinWidth < 0 || options.MinHeight < 0 ||
                options.MaxWidth < options.MinWidth || options.MaxHeight < options.MinHeight)
                throw new ArgumentOutOfRangeException(nameof(options), "Minwidth/Minheight must be >= 0 and <= Maxwidth/Maxheight.");
        }
        private static void DetachFromParent(FrameworkElement content)
        {
            switch (content.Parent)
            {
                case Panel panel:
                    panel.Children.Remove(content); break;
                case ContentControl cc when ReferenceEquals(cc.Content, content):
                    cc.Content = null; break;
                case Decorator decorator when ReferenceEquals(decorator.Child, content):
                    decorator.Child = null; break;
                case Popup popup when ReferenceEquals(popup.Child, content):
                    popup.Child = null; break;
            }

            if (content.Parent != null)
                throw new InvalidOperationException(
                    "the content already has a parent and could not be detached for display in the modal.");
        }
        private static Border CreateSurface(FrameworkElement content, ModalOptions options)
        {
            var surface = new Border
            {
                MinWidth = options.MinWidth,
                MinHeight = options.MinHeight,
                MaxWidth = options.MaxWidth,
                MaxHeight = options.MaxHeight,

                HorizontalAlignment = options.HorizontalAlignment == HorizontalAlignment.Stretch
                    ? HorizontalAlignment.Center : options.HorizontalAlignment,
                VerticalAlignment = options.VerticalAlignment == VerticalAlignment.Stretch
                    ? VerticalAlignment.Center : options.VerticalAlignment,

                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(0),
                ClipToBounds = true,
                Margin = options.Margin,

                Child = content
            };

            surface.SetResourceReference(Border.BackgroundProperty, "BackgroundFloating");
            surface.SetResourceReference(Border.BorderBrushProperty, "StrokeFloating");
            return surface;
        }
        #endregion
    }
    #region Models
    public sealed class ModalSession
    {
        private readonly Action<bool> _close;
        internal ModalSession(Action<bool> close) => _close = close;

        public void Submit() => _close(true);
        public void Cancel() => _close(false);
    }

    public sealed class ModalOptions
    {
        public bool CloseOnOverlayClick { get; init; } = true;
        public bool CloseOnEscape { get; init; } = true;
        public HorizontalAlignment HorizontalAlignment { get; init; } = HorizontalAlignment.Center;
        public VerticalAlignment VerticalAlignment { get; init; } = VerticalAlignment.Center;
        public Thickness Margin { get; init; } = new Thickness(16);

        public double MinWidth { get; init; }
        public double MinHeight { get; init; }
        public double MaxWidth { get; init; } = double.PositiveInfinity;
        public double MaxHeight { get; init; } = double.PositiveInfinity;
    }
    #endregion
}
