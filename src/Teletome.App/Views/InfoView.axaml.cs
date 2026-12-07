using Avalonia.Controls;

namespace Teletome.App.Views;

public partial class InfoView : UserControl
{
    public InfoView()
    {
        InitializeComponent();
    }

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
