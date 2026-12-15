// Модуль DOCS.dll — выходные документы (готовые запросы) и окно произвольного запроса.
using RestaurantIS.Core;

namespace RestaurantIS.Modules.Docs;

/// <summary>Базовый класс выходного документа: заголовок, запрос, параметры, «шапка» и итоговые столбцы.</summary>
public abstract class DocumentCommand : IModuleCommand
{
    protected abstract string Title { get; }
    protected abstract string Description { get; }
    protected abstract string Sql { get; }
    protected virtual string? HeaderSql => null;
    protected virtual DocParam[] Parameters => Array.Empty<DocParam>();
    protected virtual string[] Totals => Array.Empty<string>();

    public DocumentWindow Create(ModuleContext ctx) => new(ctx, Title, Description, Sql, Parameters, HeaderSql, Totals);
    public void Execute(ModuleContext ctx) => ctx.Show(Create(ctx));
}

/// <summary>Накладная на поставку: реквизиты поставщика и перечень поставленных продуктов с суммами.</summary>
public sealed class DeliveryNote : DocumentCommand
{
    protected override string Title => "Накладная на поставку продуктов";
    protected override string Description => "Перечень продуктов, поступивших от поставщика по выбранной поставке";
    protected override DocParam[] Parameters => new[]
    {
        new DocParam("delivery", "Поставка", ColType.Lookup,
            "SELECT d.delivery_id, 'Поставка № ' || d.delivery_id || ' от ' || strftime('%d.%m.%Y', d.actual_date) || ' — ' || s.supplier_name " +
            "FROM delivery d JOIN supplier s ON s.supplier_id = d.supplier_id ORDER BY d.delivery_id",
            db => db.Scalar("SELECT delivery_id FROM delivery_item GROUP BY delivery_id ORDER BY count(*) DESC, delivery_id LIMIT 1")),
    };
    protected override string HeaderSql => @"
SELECT 'Накладная № ' || d.delivery_id                                  AS ""Документ"",
       lf.abbreviation || ' «' || s.supplier_name || '», ИНН ' || s.inn  AS ""Поставщик"",
       st.city || ', ' || st.street_name || ', ' || s.house_room         AS ""Адрес поставщика"",
       b.bank_name || ', р/с ' || s.settlement_account                   AS ""Банковские реквизиты"",
       coalesce(strftime('%d.%m.%Y', d.planned_date), '—')               AS ""Плановая дата"",
       strftime('%d.%m.%Y', d.actual_date)                               AS ""Фактическая дата""
FROM delivery d
JOIN supplier s    ON s.supplier_id = d.supplier_id
JOIN legal_form lf ON lf.legal_form_id = s.legal_form_id
JOIN street st     ON st.street_id = s.street_id
JOIN bank b        ON b.bank_id = s.bank_id
WHERE d.delivery_id = @delivery";
    protected override string Sql => @"
-- Накладная на поставку: состав поставки с суммами
SELECT row_number() OVER (ORDER BY fp.product_name) AS ""№ п/п"",
       fp.product_name                              AS ""Наименование продукта"",
       u.symbol                                     AS ""Ед. изм."",
       di.quantity                                  AS ""Количество"",
       di.purchase_price                            AS ""Цена, руб."",
       round(di.quantity * di.purchase_price, 2)    AS ""Сумма, руб.""
FROM delivery_item di
JOIN food_product fp ON fp.food_product_id = di.food_product_id
JOIN unit u          ON u.unit_id = fp.unit_id
WHERE di.delivery_id = @delivery
ORDER BY fp.product_name";
    protected override string[] Totals => new[] { "Сумма, руб." };
}

/// <summary>Заявка ресторана на продукты с проверкой наличия на складе.</summary>
public sealed class RequestDocument : DocumentCommand
{
    protected override string Title => "Заявка ресторана на продукты";
    protected override string Description => "Состав заявки ресторана и наличие продуктов на складе";
    protected override DocParam[] Parameters => new[]
    {
        new DocParam("request", "Заявка", ColType.Lookup,
            "SELECT q.request_id, 'Заявка № ' || q.request_id || ' от ' || strftime('%d.%m.%Y', q.request_date) || ' — ' || r.restaurant_name " +
            "FROM request q JOIN restaurant r ON r.restaurant_id = q.restaurant_id ORDER BY q.request_id",
            db => db.Scalar("SELECT request_id FROM request_item GROUP BY request_id ORDER BY count(*) DESC, request_id LIMIT 1")),
    };
    protected override string HeaderSql => @"
SELECT 'Заявка № ' || q.request_id                                AS ""Документ"",
       r.restaurant_name                                          AS ""Ресторан"",
       st.city || ', ' || st.street_name || ', ' || r.house_room  AS ""Адрес"",
       strftime('%d.%m.%Y', q.request_date)                       AS ""Дата заявки"",
       rs.status_name                                             AS ""Статус""
FROM request q
JOIN restaurant r      ON r.restaurant_id = q.restaurant_id
JOIN street st         ON st.street_id = r.street_id
JOIN request_status rs ON rs.status_id = q.status_id
WHERE q.request_id = @request";
    protected override string Sql => @"
-- Заявка ресторана: запрошенное количество и остаток на складе
SELECT row_number() OVER (ORDER BY fp.product_name) AS ""№ п/п"",
       fp.product_name                              AS ""Продукт"",
       u.symbol                                     AS ""Ед. изм."",
       ri.quantity                                  AS ""Заказано"",
       fp.stock_balance                             AS ""Остаток на складе"",
       round(ri.quantity * fp.price, 2)             AS ""Стоимость, руб."",
       CASE WHEN fp.stock_balance >= ri.quantity THEN 'обеспечено' ELSE 'не хватает' END AS ""Наличие""
FROM request_item ri
JOIN food_product fp ON fp.food_product_id = ri.food_product_id
JOIN unit u          ON u.unit_id = fp.unit_id
WHERE ri.request_id = @request
ORDER BY fp.product_name";
    protected override string[] Totals => new[] { "Стоимость, руб." };
}

/// <summary>Сводка выручки ресторанов за период.</summary>
public sealed class RevenueSummary : DocumentCommand
{
    protected override string Title => "Выручка ресторанов за период";
    protected override string Description => "Сводный отчёт администрации сети: выручка и объём продаж каждого ресторана";
    protected override DocParam[] Parameters => new[]
    {
        new DocParam("date_from", "Период с", ColType.Date, Default: db => db.Scalar("SELECT min(report_date) FROM revenue_report")),
        new DocParam("date_to", "по", ColType.Date, Default: db => db.Scalar("SELECT max(report_date) FROM revenue_report")),
    };
    protected override string HeaderSql => @"
SELECT strftime('%d.%m.%Y', @date_from) || ' — ' || strftime('%d.%m.%Y', @date_to) AS ""Период"",
       (SELECT count(*) FROM restaurant) AS ""Ресторанов в сети""";
    protected override string Sql => @"
-- Выручка по ресторанам за период (рестораны без отчётов тоже выводятся)
SELECT r.restaurant_name                                  AS ""Ресторан"",
       count(DISTINCT rr.report_id)                       AS ""Отчётов"",
       coalesce(sum(ri.sales_volume), 0)                  AS ""Объём продаж"",
       coalesce(sum(ri.revenue), 0)                       AS ""Выручка, руб."",
       round(coalesce(sum(ri.revenue), 0) * 100.0 /
             (SELECT sum(i.revenue) FROM revenue_item i JOIN revenue_report p ON p.report_id = i.report_id
               WHERE p.report_date BETWEEN @date_from AND @date_to), 1) AS ""Доля, %""
FROM restaurant r
LEFT JOIN revenue_report rr ON rr.restaurant_id = r.restaurant_id AND rr.report_date BETWEEN @date_from AND @date_to
LEFT JOIN revenue_item ri   ON ri.report_id = rr.report_id
GROUP BY r.restaurant_id
ORDER BY ""Выручка, руб."" DESC";
    protected override string[] Totals => new[] { "Выручка, руб." };
}

/// <summary>Остатки продуктов на складах (контроль наличия товаров).</summary>
public sealed class StockBalance : DocumentCommand
{
    protected override string Title => "Остатки продуктов на складах";
    protected override string Description => "Наличие продуктов на центральном складе и складах ресторанов";
    protected override DocParam[] Parameters => new[]
    {
        new DocParam("limit", "Показать остатки не более", ColType.Decimal, Default: _ => 1000),
    };
    protected override string Sql => @"
-- Остатки продуктов и их стоимость по складам
SELECT CASE WHEN w.restaurant_id IS NULL THEN 'Центральный склад' ELSE r.restaurant_name END AS ""Склад"",
       fp.product_name                     AS ""Продукт"",
       u.symbol                            AS ""Ед. изм."",
       fp.stock_balance                    AS ""Остаток"",
       fp.price                            AS ""Цена, руб."",
       round(fp.stock_balance * fp.price, 2) AS ""Стоимость, руб."",
       CASE WHEN fp.stock_balance < 20 THEN 'заказать' ELSE '' END AS ""Отметка""
FROM food_product fp
JOIN warehouse w  ON w.warehouse_id = fp.warehouse_id
LEFT JOIN restaurant r ON r.restaurant_id = w.restaurant_id
JOIN unit u       ON u.unit_id = fp.unit_id
WHERE fp.stock_balance <= @limit
ORDER BY ""Склад"", fp.product_name";
    protected override string[] Totals => new[] { "Стоимость, руб." };
}

/// <summary>Личная карточка работника: сведения и история кадровых мероприятий.</summary>
public sealed class EmployeeCard : DocumentCommand
{
    protected override string Title => "Личная карточка работника";
    protected override string Description => "Сведения о работнике и история кадровых мероприятий (приём, перевод, увольнение)";
    protected override DocParam[] Parameters => new[]
    {
        new DocParam("employee", "Работник", ColType.Lookup, "SELECT employee_id, full_name FROM employee ORDER BY full_name",
            db => db.Scalar("SELECT employee_id FROM personnel_event GROUP BY employee_id ORDER BY count(*) DESC LIMIT 1")),
    };
    protected override string HeaderSql => @"
SELECT e.full_name                                                       AS ""ФИО"",
       e.sex || ', ' || strftime('%d.%m.%Y', e.birth_date)               AS ""Пол, дата рождения"",
       st.city || ', ' || st.street_name || ', ' || e.house_apartment    AS ""Адрес"",
       p.position_name || ' (' || pr.profession_name || ')'              AS ""Должность (профессия)"",
       d.department_name || ', ' || r.restaurant_name                    AS ""Подразделение"",
       e.years_of_service                                                AS ""Стаж, лет""
FROM employee e
JOIN street st      ON st.street_id = e.street_id
JOIN position p     ON p.position_id = e.position_id
JOIN profession pr  ON pr.profession_id = e.profession_id
JOIN department d   ON d.department_id = e.department_id
JOIN restaurant r   ON r.restaurant_id = d.restaurant_id
WHERE e.employee_id = @employee";
    protected override string Sql => @"
-- Кадровые мероприятия работника в хронологическом порядке
SELECT strftime('%d.%m.%Y', pe.event_date)        AS ""Дата"",
       t.event_type_name                          AS ""Мероприятие"",
       dt.document_type_name || ' № ' || pe.document_number ||
           ' от ' || strftime('%d.%m.%Y', pe.document_date) AS ""Документ-основание"",
       coalesce(np.position_name, '')             AS ""Новая должность"",
       coalesce(nd.department_name, '')           AS ""Новое подразделение"",
       coalesce(pe.termination_reason, '')        AS ""Причина увольнения""
FROM personnel_event pe
JOIN personnel_event_type t ON t.event_type_id = pe.event_type_id
JOIN document_type dt       ON dt.document_type_id = pe.document_type_id
LEFT JOIN position np       ON np.position_id = pe.new_position_id
LEFT JOIN department nd     ON nd.department_id = pe.new_department_id
WHERE pe.employee_id = @employee
ORDER BY pe.event_date";
}

/// <summary>Произвольный запрос: текстовое поле для SQL, результат в таблице, экспорт в файл.</summary>
public sealed class FreeQuery : DocumentCommand
{
    protected override string Title => "Произвольный запрос";
    protected override string Description => "Введите запрос SELECT и нажмите «Выполнить» (F9). Результат можно отсортировать и сохранить в файл";
    protected override string Sql => @"
-- Пример: средняя цена блюд по группам меню
SELECT g.group_name        AS ""Группа"",
       count(*)            AS ""Позиций в ассортименте"",
       round(avg(a.price), 2) AS ""Средняя цена, руб."",
       max(a.price)        AS ""Максимальная цена, руб.""
FROM assortment a
JOIN menu_product m  ON m.menu_product_id = a.menu_product_id
JOIN product_group g ON g.group_id = m.group_id
GROUP BY g.group_id
ORDER BY 3 DESC";
}
