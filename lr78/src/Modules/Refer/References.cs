// Модуль REFER.dll — справочники (нормативно-справочная информация предметной области «Сеть ресторанов»).
// Имя каждого класса совпадает со значением app_menu.function_name; головной модуль находит класс
// по имени после явной загрузки DLL и вызывает метод Execute (интерфейс IModuleCommand).
using RestaurantIS.Core;

namespace RestaurantIS.Modules.Refer;

public sealed class Banks : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "bank", Key = "bank_id", Title = "Банки", RecordName = "Банк", OrderBy = "t.bank_name",
        Description = "Банки, в которых открыты расчётные счета ресторанов и поставщиков",
        Columns =
        {
            Col.Text("bank_name", "Наименование банка", max: 150, def: "ПАО "),
            Col.Text("bik", "БИК", max: 9, pattern: Col.Bik, hint: "БИК банка в России состоит из 9 цифр и начинается с 04", watermark: "9 цифр", def: "04"),
            Col.Text("correspondent_account", "Корреспондентский счёт", max: 20, pattern: Col.Account20,
                hint: "корреспондентский счёт состоит из 20 цифр", watermark: "20 цифр", def: "30101810",
                check: v => v is string s && !s.StartsWith("301") ? "корреспондентский счёт начинается с 301." : null),
        },
        // Последние три цифры корреспондентского счёта совпадают с последними тремя цифрами БИК
        RowCheck = v => v["bik"] is string bik && v["correspondent_account"] is string ks && bik.Length == 9 && ks.Length == 20 && ks[^3..] != bik[^3..]
            ? "Последние три цифры корреспондентского счёта должны совпадать с последними тремя цифрами БИК." : null,
    };
}

public sealed class Streets : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "street", Key = "street_id", Title = "Улицы", RecordName = "Улица", OrderBy = "t.city, t.street_name",
        Description = "Адреса ресторанов, поставщиков и работников",
        Columns =
        {
            Col.Text("city", "Город", max: 60, def: "Новосибирск", pattern: @"^[А-ЯЁ][А-ЯЁа-яё\- ]*$",
                hint: "название города русскими буквами с прописной буквы"),
            Col.Text("street_name", "Улица", max: 100, def: "ул. ", check: v => System.Text.RegularExpressions.Regex.IsMatch((string)v!, @"[А-ЯЁа-яё]{2}")
                && System.Text.RegularExpressions.Regex.Replace((string)v!, @"^(ул|пр|пр-т|пер|б-р|ш|наб|пл)\.?\s*", "").Trim().Length > 0
                ? null : "укажите название улицы."),
        },
        // Уникальность (город, улица) без учёта регистра: lower() в SQLite не работает с кириллицей, поэтому проверка в программе
        DbCheck = (db, v, key) =>
        {
            string city = ((string)v["city"]!).ToLower(), street = ((string)v["street_name"]!).ToLower();
            bool exists = db.Query("SELECT street_id, city, street_name FROM street").Rows
                .Any(r => !Equals(Convert.ToString(r[0]), Convert.ToString(key)) &&
                          ((string)r[1]!).ToLower() == city && ((string)r[2]!).ToLower() == street);
            return exists ? "Такая улица в этом городе уже есть в справочнике." : null;
        },
    };
}

public sealed class Units : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "unit", Key = "unit_id", Title = "Единицы измерения", RecordName = "Единица измерения",
        Columns =
        {
            Col.Text("unit_name", "Наименование", max: 50, def: "штука"),
            Col.Text("symbol", "Обозначение", max: 10, def: "шт"),
        },
    };
}

public sealed class ProductGroups : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "product_group", Key = "group_id", Title = "Группы продукции", RecordName = "Группа",
        Description = "Группы блюд меню (закуски, первые блюда, напитки и др.)",
        Columns = { Col.Text("group_name", "Наименование группы", max: 80, def: "Новая группа") },
    };
}

public sealed class RequestStatuses : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "request_status", Key = "status_id", Title = "Статусы заявок", RecordName = "Статус",
        Columns = { Col.Text("status_name", "Наименование статуса", max: 50, def: "Новая") },
    };
}

public sealed class LegalForms : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "legal_form", Key = "legal_form_id", Title = "Организационно-правовые формы", RecordName = "ОПФ",
        Description = "Классификатор ОК 028-2012 (ОКОПФ)",
        Columns =
        {
            Col.Text("ok_028_2012_code", "Код по ОК 028-2012", max: 5, pattern: @"^[0-9]{5}$", hint: "код ОКОПФ состоит из 5 цифр", watermark: "5 цифр", def: "12300"),
            Col.Text("abbreviation", "Сокращение", max: 20, def: "ООО"),
        },
    };
}

public sealed class Positions : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "position", Key = "position_id", Title = "Должности", RecordName = "Должность", OrderBy = "t.position_name",
        Description = "Должности работников с кодами по ОКПДТР",
        Columns =
        {
            Col.Text("position_name", "Наименование должности", max: 100, def: "Повар"),
            Col.Text("okpdtr_2025_code", "Код ОКПДТР", max: 5, pattern: @"^[0-9]{5}$", hint: "код ОКПДТР состоит из 5 цифр", watermark: "5 цифр", def: "16675"),
        },
    };
}

public sealed class Professions : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "profession", Key = "profession_id", Title = "Профессии", RecordName = "Профессия", OrderBy = "t.profession_name",
        Columns = { Col.Text("profession_name", "Наименование профессии", max: 100, def: "Повар") },
    };
}

public sealed class Specialties : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "specialty", Key = "specialty_id", Title = "Специальности", RecordName = "Специальность", OrderBy = "t.specialty_name",
        Columns = { Col.Text("specialty_name", "Наименование специальности", max: 100, def: "Поварское и кондитерское дело") },
    };
}

public sealed class Qualifications : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "qualification", Key = "qualification_id", Title = "Квалификации", RecordName = "Квалификация",
        Columns = { Col.Text("qualification_name", "Наименование квалификации", max: 100, def: "1 разряд") },
    };
}

public sealed class EventTypes : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "personnel_event_type", Key = "event_type_id", Title = "Виды кадровых мероприятий", RecordName = "Вид мероприятия",
        Columns = { Col.Text("event_type_name", "Наименование", max: 80, def: "Приём") },
    };
}

public sealed class DocumentTypes : TableCommand
{
    protected override TableSpec CreateSpec() => new()
    {
        Table = "document_type", Key = "document_type_id", Title = "Виды документов", RecordName = "Вид документа",
        Description = "Документы-основания кадровых мероприятий",
        Columns = { Col.Text("document_type_name", "Наименование", max: 80, def: "Приказ") },
    };
}
