using Avalonia.Controls;

namespace Teletome.App.Views;

public partial class InfoView : UserControl
{
    public InfoView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Watch((DataContext as ViewModels.ChatViewModel)?.Info);
    }

    ViewModels.InfoViewModel? info;

    /* Раздел открывается с начала, а не с того места, докуда пролистали обзор или прошлый раздел */
    void Watch(ViewModels.InfoViewModel? next)
    {
        if (info is not null) info.PropertyChanged -= OnInfo;
        info = next;
        if (info is not null) info.PropertyChanged += OnInfo;
    }

    void OnInfo(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModels.InfoViewModel.Tab)) Body.Offset = default;
    }

    /* «Копировать ссылку», «Копировать имя файла» в меню строки раздела */
    void CopyTile(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => Controls.ClipText.Copy(this, (sender as Control)?.DataContext switch
    {
        ViewModels.LinkTile l => l.Url,
        ViewModels.RowTile r => r.Title,
        _ => null,
    });

    /* «Скрыть» ведёт оболочка: на широком окне панель прячется, на телефоне — возврат к ленте */
    public Button Close => CloseButton;

    /* Телефон, раздел «Медиа»: без карточки чата, статистики, выгрузок и участников — сразу разделы медиа;
       раздел «Участники» — карточка чата и участники без разделов медиа */
    /* Телефон: 0 — «Информация» как на компьютере, 1 — вкладка «Медиа», 2 — вкладка «Участники» (решения 35, 36).
       На вкладках нет крестика: назад ведёт нижняя панель; под заголовком — название чата */
    public int PhoneMode
    {
        set
        {
            var normal = value == 0;
            Head.IsVisible = TilesBlock.IsVisible = PeopleOuter.IsVisible = normal;
            SectionsBlock.IsVisible = false;
            PhoneMedia.IsVisible = value == 1;
            PhonePeople.IsVisible = value == 2;
            CloseButton.IsVisible = normal;
            Title.Text = value switch { 1 => "Медиа", 2 => "Участники", _ => "Информация" };
            TitleSub.IsVisible = !normal;
        }
    }

    /* «Добавить экспорт» к открытому чату — ведёт оболочка (выбор папки и пересборка чата) */
    public Button Add => AddExport;
}
