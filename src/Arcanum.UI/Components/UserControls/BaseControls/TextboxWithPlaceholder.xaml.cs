#region

using System.Windows;

#endregion

namespace Arcanum.UI.Components.UserControls.BaseControls;

public partial class TextboxWithPlaceholder
{
   public static readonly DependencyProperty PlaceholderTextProperty =
      DependencyProperty.Register(nameof(PlaceholderText), typeof(string), typeof(TextboxWithPlaceholder));

   public string PlaceholderText
   {
      get => (string)GetValue(PlaceholderTextProperty);
      set => SetValue(PlaceholderTextProperty, value);
   }

   public static readonly DependencyProperty TextProperty =
      DependencyProperty.Register(nameof(Text),
                                  typeof(string),
                                  typeof(TextboxWithPlaceholder),
                                  new FrameworkPropertyMetadata(string.Empty,
                                                                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                                                                OnTextPropertyChanged));

   public event EventHandler? TextChanged;

   private static void OnTextPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
   {
      if (d is TextboxWithPlaceholder control)
         control.TextChanged?.Invoke(control, EventArgs.Empty);
   }

   public string Text
   {
      get => (string)GetValue(TextProperty);
      set => SetValue(TextProperty, value);
   }

   public TextboxWithPlaceholder()
   {
      InitializeComponent();
   }
}