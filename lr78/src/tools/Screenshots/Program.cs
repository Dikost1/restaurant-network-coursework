// Подготовка снимков экрана для руководства пользователя.
// Окна приложения создаются на безэкранной платформе Avalonia.Headless, отрисовываются Skia и сохраняются в PNG.
// Работа ведётся с копией базы данных, исходный файл db/restaurant_is.sqlite не изменяется.
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using RestaurantIS.App;
using RestaurantIS.Core;

static class Shots
{
    static string _out = "";
    static readonly List<object> Meta = new();
    static Window? _last;

    static void Pump(int n = 6)
    {
        for (int i = 0; i < n; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    static void Shot(Window w, string name)
    {
        Pump();
        var frame = w.CaptureRenderedFrame() ?? throw new InvalidOperationException("нет кадра " + name);
        frame.Save(Path.Combine(_out, name + ".png"));
        Meta.Add(new { name, title = w.Title, width = frame.PixelSize.Width, height = frame.PixelSize.Height });
        Console.WriteLine($"{name}: {w.Title} {frame.PixelSize}");
    }

    static Window Last() { Pump(); return _last ?? throw new InvalidOperationException("окно не открыто"); }

    // Модули загружаются так же, как в приложении — явно, через ModuleLoader (без ссылок на этапе компиляции)
    static TableCommand Cmd(string dll, string fn) => (TableCommand)ModuleLoader.CreateCommand(dll, fn);

    static Window ChangePasswordWindow(Session s, string o, string n, string c) =>
        (Window)ModuleLoader.LoadModule("MISC").GetType("RestaurantIS.Modules.Misc.ChangePassword")!
            .GetMethod("Create")!.Invoke(null, new object?[] { s, o, n, c })!;

    static MenuEntry Entry(Session s, string function) => s.Menu.First(m => m.Function == function);

    static void CloseOthers(params Window[] keep)
    {
        foreach (var w in WindowHost.Windows.ToList())
            if (!keep.Contains(w)) w.Close();
        Pump();
    }

    static void CloseAll()
    {
        WindowHost.CloseAll();
        Pump();
    }

    [STAThread]
    static void Main(string[] args)
    {
        string root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        _out = Path.Combine(root, "figures", "app");
        Directory.CreateDirectory(_out);
        string exportDir = Path.Combine(root, "output");
        Directory.CreateDirectory(exportDir);

        string db = Path.Combine(Path.GetTempPath(), "restaurant_is_screens.sqlite");
        File.Copy(Path.Combine(root, "db", "restaurant_is.sqlite"), db, true);
        DbInitializer.EnsureCreated(db);
        App.DbPath = db;

        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont()
            .SetupWithoutStarting();
        // Всплывающие меню и списки рисуются внутри окна, чтобы попасть на снимок
        Application.Current!.Styles.Add(new Style(x => x.OfType<Popup>())
        {
            Setters = { new Setter(Popup.ShouldUseOverlayLayerProperty, true) },
        });
        WindowHost.WindowShown = w => _last = w;

        // 1. Окно аутентификации
        var lw = new LoginWindow(db);
        lw.Fill("admin", "Admin2026");
        lw.Show();
        Shot(lw, "01_login");
        lw.Fill("admin", "qwerty");
        lw.TryLogin();
        Shot(lw, "02_login_error");
        lw.Close();

        // 2. Главное окно администратора, меню
        var admin = Session.LogIn(db, "admin", "Admin2026");
        var mw = new MainWindow(admin);
        WindowHost.Show(mw, null, admin.Settings);
        Shot(mw, "03_main_admin");
        var refs = (MenuItem)mw.MainMenu.Items[1]!;
        refs.Open();
        Shot(mw, "04_menu_refs");
        refs.Close();
        var docsMenu = (MenuItem)mw.MainMenu.Items[5]!;
        docsMenu.Open();
        Shot(mw, "05_menu_docs");
        docsMenu.Close();

        // 3. Справочник «Банки»: просмотр, добавление (значения по умолчанию), проверка ввода, удаление
        mw.Run(Entry(admin, "Banks"));
        var banks = (TableWindow)Last();
        Shot(banks, "06_banks");
        var add = banks.CreateEditor(EditMode.Add, null);
        add.Show(banks);
        Shot(add, "07_bank_add_defaults");
        add.Close();
        var bankSpec = Cmd("REFER", "Banks").Spec;
        var bad = new EditWindow(admin.Db, bankSpec, EditMode.Add,
            new Dictionary<string, object?> { ["bank_name"] = "", ["bik"] = "04452", ["correspondent_account"] = "4070281000000000012" }, _ => null);
        bad.Show(banks);
        bad.Submit();
        Shot(bad, "08_bank_validation");
        bad.Close();
        // Успешное добавление и изменение записи
        var ok = banks.CreateEditor(EditMode.Add, null, new Dictionary<string, object?>
        {
            ["bank_name"] = "АО Банк Левобережный", ["bik"] = "045004850", ["correspondent_account"] = "30101810100000000850",
        });
        ok.Show(banks);
        Shot(ok, "08a_bank_add_filled");
        ok.Submit();
        Shot(banks, "08b_bank_added");
        var upd = banks.CreateEditor(EditMode.Edit, banks.ResultGrid.Selected, new Dictionary<string, object?> { ["bank_name"] = "ПАО Банк Левобережный" });
        upd.Show(banks);
        upd.Submit();
        Pump();
        Console.WriteLine("после изменения: " + string.Join(" | ", banks.ResultGrid.Selected!.Text));
        admin.Settings.ConfirmDelete = false;
        banks.DeleteSelected();
        Pump();
        Console.WriteLine("после удаления записей: " + banks.ResultGrid.Total);
        admin.Settings.ConfirmDelete = true;
        banks.ResultGrid.Select(2L);
        banks.DeleteSelected();
        Shot(Last(), "09_delete_confirm");
        _last!.Close();
        admin.Settings.ConfirmDelete = false;
        banks.ResultGrid.Select(1L);
        banks.DeleteSelected();
        Shot(Last(), "10_delete_fk_error");
        _last!.Close();
        admin.Settings.ConfirmDelete = true;
        CloseOthers(mw);

        // 4. Рестораны: внешние ключи заменены названиями, сортировка по убыванию, форма изменения
        mw.Run(Entry(admin, "Restaurants"));
        var rest = (TableWindow)Last();
        rest.ResultGrid.SortBy(1, descending: true);
        rest.ResultGrid.Grid.SelectedIndex = 0;
        Shot(rest, "11_restaurants_sorted");
        var edit = rest.CreateEditor(EditMode.Edit, rest.ResultGrid.Selected);
        edit.Show(rest);
        Shot(edit, "12_restaurant_edit");
        edit.Close();
        rest.ResultGrid.Select(1L);
        var deps = rest.OpenDetail(rest_spec("Подразделения"))!;
        Shot(deps, "13_restaurant_departments");
        CloseOthers(mw);

        // 5. Поиск в таблице «Работники»
        mw.Run(Entry(admin, "Employees"));
        var emp = (TableWindow)Last();
        emp.Search("повар");
        Shot(emp, "14_employees_search");
        CloseOthers(mw);

        // 6. Поставки и состав поставки (промежуточная таблица)
        mw.Run(Entry(admin, "Deliveries"));
        var del = (TableWindow)Last();
        long deliveryId = Convert.ToInt64(admin.Db.Scalar("SELECT delivery_id FROM delivery_item GROUP BY delivery_id ORDER BY count(*) DESC, delivery_id LIMIT 1"));
        del.ResultGrid.Select(deliveryId);
        Shot(del, "15_deliveries");
        var items = del.OpenDetail(Cmd("DATA", "Deliveries").Spec.Details[0])!;
        Shot(items, "16_delivery_items");
        CloseOthers(mw);

        // 7. Документы
        foreach (var (fn, name) in new[] { ("DeliveryNote", "17_doc_delivery_note"), ("RevenueSummary", "18_doc_revenue"), ("StockBalance", "19_doc_stock"), ("EmployeeCard", "20_doc_employee_card"), ("FreeQuery", "21_free_query") })
        {
            mw.Run(Entry(admin, fn));
            dynamic dw = Last();
            Shot((Window)dw, name);
            File.WriteAllText(Path.Combine(exportDir, name + ".csv"), (string)dw.ToCsv(), new System.Text.UTF8Encoding(true));
            File.WriteAllText(Path.Combine(exportDir, name + ".html"), (string)dw.ToHtml(), new System.Text.UTF8Encoding(true));
            if (fn == "FreeQuery")
            {
                dw.SqlText = "DELETE FROM employee WHERE employee_id = 1";
                dw.Run();
                Shot((Window)dw, "22_free_query_denied");
            }
            ((Window)dw).Close();
        }
        CloseOthers(mw);

        // 8. Справка
        mw.Run(Entry(admin, "Contents"));
        var help = Last();
        Shot(help, "23_help_contents");
        help.Close();
        mw.Run(Entry(admin, "About"));
        Shot(Last(), "24_about");
        _last!.Close();

        // 9. Разное: настройка, смена пароля, пользователи и права
        mw.Run(Entry(admin, "Settings"));
        Shot(Last(), "25_settings");
        _last!.Close();
        var cp = ChangePasswordWindow(admin, "Admin2026", "12345", "12345");
        cp.Show(mw);
        ((Action)cp.Tag!)();
        Shot(cp, "26_change_password_error");
        cp.Close();
        var cp2 = ChangePasswordWindow(admin, "Admin2026", "Restoran2027", "Restoran2027");
        cp2.Show(mw);
        Shot(cp2, "27_change_password");
        ((Action)cp2.Tag!)();
        Shot(Last(), "28_change_password_ok");
        _last!.Close();
        Pump();
        mw.Run(Entry(admin, "Users"));
        dynamic users = Last();
        users.Grid.Select(2L);
        Shot((Window)users, "29_users");
        Window rights = users.OpenRights();
        Shot(rights, "30_rights_kitchen");
        CloseAll();

        // 10. Пользователь с ограниченными правами — заведующий кухней
        var kitchen = Session.LogIn(db, "kitchen", "Kitchen2026");
        var mwk = new MainWindow(kitchen);
        WindowHost.Show(mwk, null, kitchen.Settings);
        Shot(mwk, "31_main_kitchen");
        var stock = (MenuItem)mwk.MainMenu.Items.Cast<MenuItem>().First(m => (m.Header as string)!.Contains("Склад"));
        stock.Open();
        Shot(mwk, "32_menu_kitchen");
        stock.Close();
        mwk.Run(Entry(kitchen, "FoodProducts"));
        var food = (TableWindow)Last();
        food.ResultGrid.Grid.SelectedIndex = 0;
        Shot(food, "33_kitchen_food_readonly");
        CloseOthers(mwk);
        mwk.Run(Entry(kitchen, "Requests"));
        var req = (TableWindow)Last();
        long requestId = Convert.ToInt64(kitchen.Db.Scalar("SELECT max(request_id) FROM request"));
        req.ResultGrid.Select(requestId);
        var reqItems = req.OpenDetail(Cmd("DATA", "Requests").Spec.Details[0])!;
        var reqSpec = Cmd("DATA", "Requests").Spec.Details[0].Spec();
        var values = reqItems.DefaultValues();
        values["quantity"] = 100000.0;
        var trig = new EditWindow(kitchen.Db, reqSpec, EditMode.Add, values, v =>
        {
            kitchen.Db.Execute("INSERT INTO request_item (request_id, food_product_id, quantity) VALUES (@r, @f, @q)",
                new Dictionary<string, object?> { ["r"] = v["request_id"], ["f"] = v["food_product_id"], ["q"] = v["quantity"] });
            return null;
        }, "request_id");
        trig.Show(reqItems);
        trig.Submit();
        Shot(trig, "34_request_trigger_error");
        trig.Close();
        CloseAll();
        kitchen.Dispose();

        // 11. Менеджер по закупкам: права RE на заявки, запрет чтения служебных таблиц
        var buyer = Session.LogIn(db, "buyer", "Buyer2026");
        var mwb = new MainWindow(buyer);
        WindowHost.Show(mwb, null, buyer.Settings);
        Shot(mwb, "35_main_buyer");
        mwb.Run(Entry(buyer, "Requests"));
        var breq = (TableWindow)Last();
        breq.ResultGrid.Grid.SelectedIndex = 0;
        Shot(breq, "36_buyer_requests");
        breq.Close();
        mwb.Run(Entry(buyer, "FreeQuery"));
        dynamic fq = Last();
        fq.SqlText = "SELECT login, password_hash FROM app_user";
        fq.Run();
        Shot((Window)fq, "37_buyer_query_denied");
        CloseAll();
        buyer.Dispose();

        // 12. Настройки: тёмная тема и крупный шрифт
        mw = new MainWindow(admin);
        WindowHost.Show(mw, null, admin.Settings);
        admin.Settings.Theme = "Dark";
        admin.Settings.FontSize = 16;
        WindowHost.ApplyAll(admin.Settings);
        mw.Run(Entry(admin, "FoodProducts"));
        var dark = (TableWindow)Last();
        dark.ResultGrid.Grid.SelectedIndex = 2;
        Shot(dark, "38_dark_theme");
        CloseAll();
        admin.Settings.Theme = "Light";
        admin.Settings.FontSize = 14;
        WindowHost.ApplyAll(admin.Settings);

        // 13. Выход: возврат к окну аутентификации
        var back = new LoginWindow(db, "admin");
        back.Show();
        Shot(back, "39_logout_login");
        back.Close();

        File.WriteAllText(Path.Combine(_out, "index.json"), JsonSerializer.Serialize(Meta, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        admin.Dispose();
        Console.WriteLine("Готово: " + _out);

        static DetailSpec rest_spec(string title) => Cmd("DATA", "Restaurants").Spec.Details.First(d => d.Title == title);
    }
}
