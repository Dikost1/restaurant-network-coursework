// Модуль HELP.dll — справочная система («Содержание») и окно «О программе».
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RestaurantIS.Core;

namespace RestaurantIS.Modules.Help;

/// <summary>Разделы справочной системы.</summary>
public static class HelpTopics
{
    public static readonly (string Title, string Text)[] All =
    {
        ("1. Назначение программы",
         "Информационная система «Сеть ресторанов» предназначена для администрации сети ресторанов. Она позволяет вести " +
         "сведения о ресторанах и их подразделениях, ассортименте, продуктах на складах, поставщиках и поставках, заявках " +
         "ресторанов, выручке и кадровом учёте, а также формировать выходные документы.\n\n" +
         "Данные хранятся в базе SQLite (файл db/restaurant_is.sqlite)."),
        ("2. Вход в систему",
         "При запуске открывается окно «Вход в систему». Введите имя пользователя и пароль и нажмите «Войти» (Enter). " +
         "Пароль не отображается на экране. После трёх неудачных попыток подряд вход блокируется на 30 секунд.\n\n" +
         "Пароли хранятся в базе только в виде хеша PBKDF2-SHA256 с солью, поэтому восстановить забытый пароль нельзя — " +
         "администратор может назначить новый в окне «Разное → Пользователи и права»."),
        ("3. Главное меню и права доступа",
         "Состав главного меню хранится в таблице app_menu и строится при входе в систему по правам пользователя " +
         "(таблица app_user_right). Пользователь видит только те пункты, на которые у него есть право R (чтение).\n\n" +
         "Права на каждый пункт: R — просмотр, W — добавление записей, E — изменение, D — удаление. Кнопки, на которые нет прав, " +
         "недоступны. Текущие права показаны в строке состояния окна таблицы.\n\n" +
         "Пункты меню: Разное, Справочники, Рестораны, Склад и закупки, Кадры, Документы, Справка, Выход."),
        ("4. Работа со справочниками и таблицами",
         "Окно таблицы содержит меню «Команды», панель кнопок, строку поиска, таблицу и строку состояния.\n\n" +
         "• Добавить (Insert) — открывает форму новой записи, поля заполнены значениями по умолчанию.\n" +
         "• Изменить (F2, Enter, двойной щелчок) — форма изменения выбранной записи. Без права E форма открывается только для просмотра.\n" +
         "• Удалить (Delete) — удаление выбранной записи после подтверждения. Запись, на которую ссылаются другие таблицы, удалить нельзя.\n" +
         "• Обновить (F5) — перечитать данные из базы.\n" +
         "• Сортировка — щелчок по заголовку столбца: первый щелчок — по возрастанию (▲), повторный — по убыванию (▼).\n" +
         "• Поиск (Ctrl+F) — введите текст, выберите столбец или «во всех столбцах» и нажмите «Найти» (Enter); «Сбросить» показывает все записи.\n\n" +
         "Вместо кодов внешних ключей в таблицах показываются названия из справочников, а в формах — выпадающие списки."),
        ("5. Связанные таблицы",
         "Промежуточные таблицы открываются кнопками из главных таблиц для выбранной записи: «Состав поставки» из окна «Поставки», " +
         "«Состав заявки» из окна «Заявки ресторанов», «Строки отчёта» из окна «Отчёты о выручке», «Ассортимент» и «Подразделения» " +
         "из окна «Рестораны сети», «Кадровые мероприятия» из окна «Работники». Новая запись в связанной таблице сразу " +
         "привязывается к выбранной записи главной таблицы."),
        ("6. Проверка вводимых данных",
         "Перед сохранением форма проверяет данные: заполнение обязательных полей (отмечены *), формат телефона (+7XXXXXXXXXX), " +
         "длину ИНН (10 или 12 цифр), БИК (9 цифр), расчётного счёта (20 цифр), положительность цен и количеств, корректность дат " +
         "(фактическая дата поставки не раньше плановой, дата не в будущем, возраст работника 14–100 лет). Ошибки перечисляются " +
         "под полями формы, запись не сохраняется, пока они не исправлены.\n\n" +
         "Ограничения и триггеры базы данных также действуют: например, количество в заявке не может превышать остаток на складе."),
        ("7. Документы",
         "Пункт «Документы» содержит выходные документы: накладная на поставку, заявка ресторана, выручка ресторанов за период, " +
         "остатки продуктов на складах, личная карточка работника, а также «Произвольный запрос».\n\n" +
         "Окно документа содержит параметры (например, номер поставки), текстовое поле с SQL-запросом, кнопку «Выполнить» (F9), " +
         "таблицу результата и кнопки экспорта: «Экспорт в Excel (CSV)» и «Экспорт в Word (HTML)». Текст запроса можно изменить; " +
         "разрешены только запросы на выборку данных (SELECT), изменить данные из окна документа нельзя."),
        ("8. Настройка и смена пароля",
         "«Разное → Настройка» — размер шрифта, тема оформления (светлая/тёмная), компактные строки таблиц, подтверждение удаления. " +
         "Настройки сохраняются для каждого пользователя.\n\n" +
         "«Разное → Сменить пароль» — введите текущий пароль, новый пароль и его подтверждение. Новый пароль должен содержать " +
         "не менее 8 символов, буквы и цифры и не должен совпадать с текущим."),
        ("9. Выход",
         "Пункт меню «Выход» завершает сеанс пользователя: закрываются все окна, и открывается окно входа в систему. " +
         "Закрытие главного окна завершает работу программы."),
    };
}

public sealed class Contents : IModuleCommand
{
    public void Execute(ModuleContext ctx) => ctx.Show(Create());

    public static Window Create(int topic = 0)
    {
        var w = new Window { Title = "Справка — содержание", Width = 980, Height = 600, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var list = new ListBox { ItemsSource = HelpTopics.All.Select(t => t.Title).ToList(), Width = 330 };
        var title = Ui.Label("", 18, FontWeight.SemiBold);
        var text = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
        var page = new StackPanel { Margin = new Thickness(20, 14), Spacing = 10 };
        page.Children.Add(title);
        page.Children.Add(text);
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedIndex < 0) return;
            title.Text = HelpTopics.All[list.SelectedIndex].Title;
            text.Text = HelpTopics.All[list.SelectedIndex].Text;
        };
        list.SelectedIndex = topic;

        var left = new DockPanel();
        var caption = Ui.Label("Оглавление", 14, FontWeight.SemiBold);
        caption.Margin = new Thickness(12, 10, 12, 6);
        DockPanel.SetDock(caption, Dock.Top);
        left.Children.Add(caption);
        left.Children.Add(list);
        var leftBorder = new Border { BorderThickness = new Thickness(0, 0, 1, 0), BorderBrush = Brushes.LightGray, Child = left };

        var body = new DockPanel();
        DockPanel.SetDock(leftBorder, Dock.Left);
        body.Children.Add(leftBorder);
        body.Children.Add(Ui.Scroll(page));

        var root = new DockPanel();
        var header = Ui.Header("Справочная система", "Информационная система «Сеть ресторанов»");
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(body);
        w.Content = root;
        return w;
    }
}

public sealed class About : IModuleCommand
{
    public void Execute(ModuleContext ctx)
    {
        var w = Create(ctx.Session);
        WindowHost.Apply(w, ctx.Session.Settings);
        w.ShowDialog(ctx.Owner);
        WindowHost.WindowShown?.Invoke(w);
    }

    public static Window Create(Session s)
    {
        var w = new Window
        {
            Title = "О программе", Width = 520, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
        };
        var logo = new Border
        {
            Width = 72, Height = 72, CornerRadius = new CornerRadius(14), Background = Ui.Accent, VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = "СР", FontSize = 30, FontWeight = FontWeight.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var info = new StackPanel { Spacing = 4, Margin = new Thickness(18, 0, 0, 0) };
        info.Children.Add(Ui.Label("Сеть ресторанов", 22, FontWeight.Bold));
        info.Children.Add(Ui.Label("Информационная система учёта деятельности сети ресторанов", 13, FontWeight.Normal, Ui.Muted));
        info.Children.Add(Ui.Label("Версия 1.0 (лабораторная работа № 7–8)", 13));
        info.Children.Add(new Border { Height = 8 });
        info.Children.Add(Ui.Label("Разработчик: Ермаков Н. В., гр. АП-426"));
        info.Children.Add(Ui.Label("Новосибирский государственный технический университет, кафедра АСУ"));
        info.Children.Add(Ui.Label("Дисциплина «Базы данных», 2026 г."));
        info.Children.Add(new Border { Height = 8 });
        string sqliteVersion = s.Db.Scalar("SELECT sqlite_version()")?.ToString() ?? "?";
        info.Children.Add(Ui.Label($"Платформа: .NET {Environment.Version}, Avalonia UI 11.3, SQLite {sqliteVersion}", 12, FontWeight.Normal, Ui.Muted));
        info.Children.Add(Ui.Label($"База данных: {Path.GetFileName(s.Db.Path)}", 12, FontWeight.Normal, Ui.Muted));
        info.Children.Add(Ui.Label($"Пользователь: {s.User.FullName} ({s.User.Login})", 12, FontWeight.Normal, Ui.Muted));

        var top = new DockPanel { Margin = new Thickness(22, 22, 22, 12) };
        DockPanel.SetDock(logo, Dock.Left);
        top.Children.Add(logo);
        top.Children.Add(info);
        var ok = new Button { Content = "ОК", IsDefault = true, IsCancel = true, MinWidth = 90, HorizontalAlignment = HorizontalAlignment.Right, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new Thickness(22, 0, 22, 18) };
        ok.Classes.Add("accent");
        ok.Click += (_, _) => w.Close();
        var root = new StackPanel();
        root.Children.Add(top);
        root.Children.Add(ok);
        w.Content = root;
        return w;
    }
}
