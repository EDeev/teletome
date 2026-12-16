using Avalonia.Controls;

namespace Teletome.App.Views;

public partial class FavoritesView : UserControl
{
    public FavoritesView() => InitializeComponent();

    /* Телефон: слева «назад» к списку вместо крестика справа */
    public bool IsPhone { set { BackButton.IsVisible = value; CloseButton.IsVisible = !value; } }
}
