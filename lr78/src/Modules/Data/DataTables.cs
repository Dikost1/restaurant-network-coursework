// Модуль DATA.dll — основные (не справочные) таблицы: рестораны, склад и закупки, кадры.
// Промежуточные таблицы (состав поставки, состав заявки, строки отчёта о выручке, ассортимент)
// открываются кнопками из связанных с ними таблиц.
using RestaurantIS.Core;

namespace RestaurantIS.Modules.Data;

/// <summary>Описания таблиц и выражения для показа названий вместо внешних ключей.</summary>
public static class Specs
{
    // Выражения для отображения записей справочников
    const string StreetName = "city || ', ' || street_name";
    const string WarehouseName = "CASE WHEN restaurant_id IS NULL THEN 'Центральный склад' ELSE 'Склад: ' || " +
                                 "(SELECT restaurant_name FROM restaurant r WHERE r.restaurant_id = warehouse.restaurant_id) END";
    const string UnitName = "unit_name || ' (' || symbol || ')'";
    const string FoodName = "product_name || ', ' || (SELECT symbol FROM unit u WHERE u.unit_id = food_product.unit_id)";
    const string SupplierName = "(SELECT abbreviation FROM legal_form l WHERE l.legal_form_id = supplier.legal_form_id) || ' «' || supplier_name || '»'";
    const string DepartmentName = "department_name || ' — ' || (SELECT restaurant_name FROM restaurant r WHERE r.restaurant_id = department.restaurant_id)";
    const string LegalFormName = "abbreviation || ' (' || ok_028_2012_code || ')'";

    static ColumnSpec Street(string name = "street_id") => Col.Lookup(name, "Улица", "street", "street_id", StreetName);
    static ColumnSpec Bank() => Col.Lookup("bank_id", "Банк", "bank", "bank_id", "bank_name");
    static ColumnSpec Restaurant() => Col.Lookup("restaurant_id", "Ресторан", "restaurant", "restaurant_id", "restaurant_name");
    static ColumnSpec Food() => Col.Lookup("food_product_id", "Продукт", "food_product", "food_product_id", FoodName);

    public static TableSpec Restaurants() => new()
    {
        Table = "restaurant", Key = "restaurant_id", Title = "Рестораны сети", RecordName = "Ресторан", OrderBy = "t.restaurant_name",
        Description = "Рестораны: юридический адрес, банковские реквизиты, директор",
        Columns =
        {
            Col.Text("restaurant_name", "Название", max: 120, def: "Ресторан «»",
                check: v => System.Text.RegularExpressions.Regex.IsMatch((string)v!, "«\\s*»") || !System.Text.RegularExpressions.Regex.IsMatch((string)v!, @"\p{L}")
                    ? "укажите название ресторана (в кавычках «» не должно быть пусто)." : null),
            Street(),
            Col.Text("house_room", "Дом, помещение", max: 40, def: "д. 1"),
            Bank(),
            Col.Text("settlement_account", "Расчётный счёт", max: 20, pattern: Col.Account20, hint: "расчётный счёт состоит из 20 цифр", watermark: "20 цифр", def: "40702810"),
            Col.Text("inn", "ИНН", max: 12, pattern: Col.Inn, hint: "ИНН организации — 10 цифр, ИП — 12 цифр", watermark: "10 или 12 цифр", def: "5402"),
            Col.Text("director_name", "ФИО директора", max: 120, pattern: Col.FullName, hint: Col.FullNameHint),
            Col.Text("director_phone", "Телефон директора", max: 12, pattern: Col.Phone, hint: Col.PhoneHint, watermark: "+7XXXXXXXXXX", def: "+7"),
        },
        Details =
        {
            new("Подразделения", Departments, "restaurant_id", "Departments"),
            new("Ассортимент", Assortment, "restaurant_id", "Assortment"),
            new("Заявки", Requests, "restaurant_id", "Requests"),
            new("Отчёты о выручке", RevenueReports, "restaurant_id", "RevenueReports"),
        },
    };

    public static TableSpec Departments() => new()
    {
        Table = "department", Key = "department_id", Title = "Подразделения", RecordName = "Подразделение",
        Description = "Кухня, зал обслуживания, бар и вспомогательные подразделения ресторанов",
        Columns =
        {
            Restaurant(),
            Col.Text("department_name", "Подразделение", max: 80, def: "Кухня"),
            Col.Text("purpose", "Назначение", req: false, max: 200, multiline: true),
        },
        Details = { new("Работники", Employees, "department_id", "Employees") },
    };

    public static TableSpec Warehouses() => new()
    {
        Table = "warehouse", Key = "warehouse_id", Title = "Склады", RecordName = "Склад",
        Description = "Центральный склад сети (ресторан не указан) и склады ресторанов",
        Columns = { Col.Lookup("restaurant_id", "Ресторан (пусто — центральный склад)", "restaurant", "restaurant_id", "restaurant_name", req: false) },
        DbCheck = (db, v, key) => v["restaurant_id"] == null &&
            Convert.ToInt64(db.Scalar("SELECT count(*) FROM warehouse WHERE restaurant_id IS NULL AND warehouse_id IS NOT @k",
                new Dictionary<string, object?> { ["k"] = key })) > 0
            ? "Центральный склад уже существует: укажите ресторан, для которого создаётся склад." : null,
        Details = { new("Продукты на складе", FoodProducts, "warehouse_id", "FoodProducts") },
    };

    public static TableSpec MenuProducts() => new()
    {
        Table = "menu_product", Key = "menu_product_id", Title = "Блюда меню", RecordName = "Блюдо", OrderBy = "t.product_name",
        Columns =
        {
            Col.Text("product_name", "Название блюда", max: 120),
            Col.Lookup("group_id", "Группа", "product_group", "group_id", "group_name"),
        },
        Details = { new("В ассортименте", Assortment, "menu_product_id", "Assortment") },
    };

    public static TableSpec Assortment() => new()
    {
        Table = "assortment", Key = "assortment_id", Title = "Ассортимент ресторанов", RecordName = "Позиция ассортимента",
        Description = "Блюда, которые подаются в ресторане, и их цены",
        Columns =
        {
            Restaurant(),
            Col.Lookup("menu_product_id", "Блюдо", "menu_product", "menu_product_id", "product_name"),
            Col.Dec("price", "Цена, руб.", min: 0, minExclusive: true, max: 1_000_000, def: 100.0, scale: 2),
        },
    };

    public static TableSpec FoodProducts() => new()
    {
        Table = "food_product", Key = "food_product_id", Title = "Продукты питания", RecordName = "Продукт", OrderBy = "t.product_name",
        Description = "Продукты на складах: цена, единица измерения и текущий остаток",
        Columns =
        {
            Col.Text("product_name", "Наименование", max: 120),
            Col.Lookup("unit_id", "Единица измерения", "unit", "unit_id", UnitName, defaultWhere: "symbol = 'кг'"),
            Col.Dec("price", "Цена, руб.", min: 0, minExclusive: true, max: 10_000_000, def: 1.0, scale: 2),
            Col.Dec("stock_balance", "Остаток", min: 0, max: 1_000_000_000, def: 0.0, scale: 3),
            Col.Lookup("warehouse_id", "Склад", "warehouse", "warehouse_id", WarehouseName, defaultWhere: "restaurant_id IS NULL"),
        },
        Details = { new("Поставки продукта", DeliveryItems, "food_product_id", "Deliveries") },
    };

    public static TableSpec Suppliers() => new()
    {
        Table = "supplier", Key = "supplier_id", Title = "Поставщики", RecordName = "Поставщик", OrderBy = "t.supplier_name",
        Description = "Поставщики продуктов питания: реквизиты и контакты",
        Columns =
        {
            Col.Text("supplier_name", "Название", max: 120),
            Col.Lookup("legal_form_id", "ОПФ", "legal_form", "legal_form_id", LegalFormName),
            Col.Text("manager_name", "ФИО руководителя", max: 120, pattern: Col.FullName, hint: Col.FullNameHint),
            Col.Text("manager_phone", "Телефон руководителя", max: 12, pattern: Col.Phone, hint: Col.PhoneHint, watermark: "+7XXXXXXXXXX", def: "+7"),
            Street(),
            Col.Text("house_room", "Дом, помещение", max: 40, def: "д. 1"),
            Bank(),
            Col.Text("settlement_account", "Расчётный счёт", max: 20, pattern: Col.Account20, hint: "расчётный счёт состоит из 20 цифр", watermark: "20 цифр", def: "40702810"),
            Col.Text("inn", "ИНН", max: 12, pattern: Col.Inn, hint: "ИНН организации — 10 цифр, ИП — 12 цифр", watermark: "10 или 12 цифр", def: "54"),
            Col.Text("sales_phone", "Телефон отдела сбыта", req: false, max: 12, pattern: Col.Phone, hint: Col.PhoneHint, watermark: "+7XXXXXXXXXX"),
        },
        Details = { new("Поставки", Deliveries, "supplier_id", "Deliveries") },
    };

    public static TableSpec Deliveries() => new()
    {
        Table = "delivery", Key = "delivery_id", Title = "Поставки", RecordName = "Поставка", OrderBy = "t.actual_date DESC, t.delivery_id",
        Description = "Поставки продуктов: плановая и фактическая даты",
        Columns =
        {
            Col.Lookup("supplier_id", "Поставщик", "supplier", "supplier_id", SupplierName),
            Col.Date("planned_date", "Плановая дата", req: false, today: false, check: v =>
                DateTime.ParseExact((string)v!, "yyyy-MM-dd", null) < Col.MinDocumentDate ? $"дата не может быть раньше {Col.MinDocumentDate:dd.MM.yyyy}." : null),
            Col.Date("actual_date", "Фактическая дата", check: Col.NotFuture),
        },
        RowCheck = v => v["planned_date"] is string p && v["actual_date"] is string a && string.CompareOrdinal(a, p) < 0
            ? "Фактическая дата поставки не может быть раньше плановой." : null,
        Details = { new("Состав поставки", DeliveryItems, "delivery_id", "Deliveries") },
    };

    public static TableSpec DeliveryItems() => new()
    {
        Table = "delivery_item", Key = "delivery_item_id", Title = "Состав поставки", RecordName = "Позиция",
        Description = "При добавлении позиции остаток продукта на складе увеличивается (триггер БД)",
        Columns =
        {
            Col.Lookup("delivery_id", "Поставка", "delivery", "delivery_id", "'Поставка № ' || delivery_id || ' от ' || actual_date"),
            Food(),
            Col.Dec("purchase_price", "Закупочная цена, руб.", min: 0, max: 10_000_000, def: 0.0, scale: 2),
            Col.Dec("quantity", "Количество", min: 0, minExclusive: true, max: 1_000_000_000, def: 1.0, scale: 3),
        },
    };

    public static TableSpec Requests() => new()
    {
        Table = "request", Key = "request_id", Title = "Заявки ресторанов", RecordName = "Заявка", OrderBy = "t.request_date DESC, t.request_id",
        Description = "Заявки ресторанов на пополнение запасов продуктов",
        Columns =
        {
            Restaurant(),
            Col.Date("request_date", "Дата заявки", check: Col.NotFuture),
            Col.Lookup("status_id", "Статус", "request_status", "status_id", "status_name", defaultWhere: "status_name = 'Новая'"),
        },
        Details = { new("Состав заявки", RequestItems, "request_id", "Requests") },
    };

    public static TableSpec RequestItems() => new()
    {
        Table = "request_item", Key = "request_item_id", Title = "Состав заявки", RecordName = "Позиция",
        Description = "Количество в заявке не может превышать остаток продукта на складе (триггер БД)",
        Columns =
        {
            Col.Lookup("request_id", "Заявка", "request", "request_id", "'Заявка № ' || request_id || ' от ' || request_date"),
            Food(),
            Col.Dec("quantity", "Количество", min: 0, minExclusive: true, max: 1_000_000_000, def: 1.0, scale: 3),
        },
    };

    public static TableSpec RevenueReports() => new()
    {
        Table = "revenue_report", Key = "report_id", Title = "Отчёты о выручке", RecordName = "Отчёт", OrderBy = "t.report_date DESC",
        Description = "Ежедневные отчёты ресторанов о выручке",
        Columns =
        {
            Col.Date("report_date", "Дата отчёта", check: Col.NotFuture),
            Restaurant(),
        },
        Details = { new("Строки отчёта", RevenueItems, "report_id", "RevenueReports") },
    };

    public static TableSpec RevenueItems() => new()
    {
        Table = "revenue_item", Key = "revenue_item_id", Title = "Строки отчёта о выручке", RecordName = "Строка",
        Columns =
        {
            Col.Lookup("report_id", "Отчёт", "revenue_report", "report_id", "'Отчёт № ' || report_id || ' от ' || report_date"),
            Col.Lookup("group_id", "Группа продукции", "product_group", "group_id", "group_name"),
            Col.Lookup("unit_id", "Единица измерения", "unit", "unit_id", UnitName, defaultWhere: "symbol = 'шт'"),
            Col.Dec("sales_volume", "Объём продаж", min: 0, max: 1_000_000_000, def: 0.0, scale: 3),
            Col.Dec("revenue", "Выручка, руб.", min: 0, max: 1_000_000_000_000, def: 0.0, scale: 2),
        },
    };

    public static TableSpec Employees() => new()
    {
        Table = "employee", Key = "employee_id", Title = "Работники", RecordName = "Работник", OrderBy = "t.full_name",
        Description = "Личные данные работников, должность и подразделение",
        Columns =
        {
            Col.Text("full_name", "ФИО", max: 120, pattern: Col.FullName, hint: Col.FullNameHint),
            Col.Choice("sex", "Пол", new[] { "М", "Ж" }),
            Col.Date("birth_date", "Дата рождения", today: false, check: v =>
            {
                var d = DateTime.ParseExact((string)v!, "yyyy-MM-dd", null);
                int age = Col.Age(d, DateTime.Today);
                return age is < 14 or > 100 ? "возраст работника должен быть от 14 до 100 лет." : null;
            }),
            Street(),
            Col.Text("house_apartment", "Дом, квартира", max: 40, def: "д. 1, кв. 1"),
            Col.Int("years_of_service", "Стаж, лет", min: 0, max: 80, def: 0L),
            Col.Lookup("position_id", "Должность", "position", "position_id", "position_name"),
            Col.Lookup("profession_id", "Профессия", "profession", "profession_id", "profession_name"),
            Col.Lookup("specialty_id", "Специальность", "specialty", "specialty_id", "specialty_name", req: false),
            Col.Lookup("qualification_id", "Квалификация", "qualification", "qualification_id", "qualification_name", req: false),
            Col.Lookup("department_id", "Подразделение", "department", "department_id", DepartmentName),
        },
        Details = { new("Кадровые мероприятия", PersonnelEvents, "employee_id", "PersonnelEvents") },
        // Стаж не может быть больше времени, прошедшего с 14 лет
        RowCheck = v => v["birth_date"] is string b && v["years_of_service"] is long y &&
                        y > Col.Age(DateTime.ParseExact(b, "yyyy-MM-dd", null), DateTime.Today) - 14
            ? "Стаж не может превышать число лет, прошедших с 14-летнего возраста работника." : null,
    };

    public static TableSpec PersonnelEvents() => new()
    {
        Table = "personnel_event", Key = "event_id", Title = "Кадровые мероприятия", RecordName = "Мероприятие", OrderBy = "t.event_date DESC",
        Description = "Приём, перевод, увольнение и другие мероприятия с документами-основаниями",
        Columns =
        {
            Col.Lookup("employee_id", "Работник", "employee", "employee_id", "full_name"),
            Col.Lookup("event_type_id", "Вид мероприятия", "personnel_event_type", "event_type_id", "event_type_name"),
            Col.Date("event_date", "Дата мероприятия"),
            Col.Lookup("document_type_id", "Документ", "document_type", "document_type_id", "document_type_name", defaultWhere: "document_type_name = 'Приказ'"),
            Col.Date("document_date", "Дата документа", check: Col.NotFuture),
            Col.Text("document_number", "Номер документа", max: 30, def: "ПР-", pattern: @"[0-9]", hint: "номер документа должен содержать цифры (например, ПР-015)"),
            Col.Text("termination_reason", "Причина увольнения", req: false, max: 200),
            Col.Lookup("new_position_id", "Новая должность", "position", "position_id", "position_name", req: false),
            Col.Lookup("new_department_id", "Новое подразделение", "department", "department_id", DepartmentName, req: false),
        },
        RowCheck = v => v["termination_reason"] != null && (v["new_position_id"] != null || v["new_department_id"] != null)
            ? "При увольнении не указываются новая должность и новое подразделение." : null,
        DbCheck = (db, v, _) =>
        {
            var args = new Dictionary<string, object?> { ["t"] = v["event_type_id"], ["e"] = v["employee_id"] };
            string type = db.Scalar("SELECT event_type_name FROM personnel_event_type WHERE event_type_id = @t", args) as string ?? "";
            bool dismissal = type == "Увольнение";
            if (dismissal && v["termination_reason"] == null) return "Для увольнения укажите причину увольнения.";
            if (!dismissal && v["termination_reason"] != null) return "Причина увольнения указывается только для мероприятия «Увольнение».";
            if (v["event_date"] is string ev)
            {
                var date = DateTime.ParseExact(ev, "yyyy-MM-dd", null);
                if (date > DateTime.Today.AddYears(1)) return "Дата мероприятия не может быть позже чем через год от текущей даты.";
                if (db.Scalar("SELECT birth_date FROM employee WHERE employee_id = @e", args) is string birth &&
                    date < DateTime.ParseExact(birth, "yyyy-MM-dd", null).AddYears(14))
                    return "Дата мероприятия раньше, чем работнику исполнилось 14 лет.";
            }
            return null;
        },
    };

    public static TableSpec EmployeeArchive() => new()
    {
        Table = "employee_archive", Key = "employee_id", Title = "Архив уволенных работников", ReadOnly = true, KeyHeader = "Таб. №",
        Description = "Заполняется триггером при удалении работника (через 5 лет после увольнения)",
        Columns =
        {
            Col.Text("full_name", "ФИО"),
            Col.Date("birth_date", "Дата рождения"),
            Col.Date("termination_date", "Дата увольнения"),
            Col.Text("termination_reason", "Причина", req: false),
            Col.Int("events_count", "Мероприятий"),
            Col.Text("archived_at", "Перенесён в архив"),
        },
    };

    public static TableSpec StockLog() => new()
    {
        Table = "stock_movement_log", Key = "log_id", Title = "Журнал движения продуктов", ReadOnly = true, OrderBy = "t.log_id DESC",
        Description = "Изменения остатков на складе, записанные триггерами при поставках",
        Columns =
        {
            Food(),
            Col.Dec("delta", "Изменение"),
            Col.Dec("stock_after", "Остаток после"),
            Col.Text("reason", "Основание"),
            Col.Text("logged_at", "Дата и время"),
        },
    };
}

// Функции модуля (имена классов = app_menu.function_name)
public sealed class Restaurants : TableCommand { protected override TableSpec CreateSpec() => Specs.Restaurants(); }
public sealed class Departments : TableCommand { protected override TableSpec CreateSpec() => Specs.Departments(); }
public sealed class Warehouses : TableCommand { protected override TableSpec CreateSpec() => Specs.Warehouses(); }
public sealed class MenuProducts : TableCommand { protected override TableSpec CreateSpec() => Specs.MenuProducts(); }
public sealed class Assortment : TableCommand { protected override TableSpec CreateSpec() => Specs.Assortment(); }
public sealed class FoodProducts : TableCommand { protected override TableSpec CreateSpec() => Specs.FoodProducts(); }
public sealed class Suppliers : TableCommand { protected override TableSpec CreateSpec() => Specs.Suppliers(); }
public sealed class Deliveries : TableCommand { protected override TableSpec CreateSpec() => Specs.Deliveries(); }
public sealed class Requests : TableCommand { protected override TableSpec CreateSpec() => Specs.Requests(); }
public sealed class RevenueReports : TableCommand { protected override TableSpec CreateSpec() => Specs.RevenueReports(); }
public sealed class Employees : TableCommand { protected override TableSpec CreateSpec() => Specs.Employees(); }
public sealed class PersonnelEvents : TableCommand { protected override TableSpec CreateSpec() => Specs.PersonnelEvents(); }
public sealed class EmployeeArchive : TableCommand { protected override TableSpec CreateSpec() => Specs.EmployeeArchive(); }
public sealed class StockLog : TableCommand { protected override TableSpec CreateSpec() => Specs.StockLog(); }
