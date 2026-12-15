# ЛР 7–8. Информационная система «Сеть ресторанов» (C#, Avalonia UI, SQLite)

- Сборка и запуск: `dotnet run --project src/RestaurantIS.App` (нужен .NET SDK 10).
- База данных: `db/restaurant_is.sqlite` (служебные таблицы создаются при первом запуске из `sql/lr78_app_schema.sql`; триггеры на изменение строк из `sql/lr78_triggers_update.sql` создаются при каждом запуске, если их нет).
- Новые пользователи: войти как admin → «Разное → Пользователи и права» → «Добавить пользователя», затем «Права доступа…».
- Пользователи: admin / Admin2026, kitchen / Kitchen2026, buyer / Buyer2026, accountant / Account2026.
- Модули DLL (REFER, DATA, DOCS, MISC, HELP) копируются в подпапку `Modules` и загружаются явно (`Assembly.LoadFrom`).
- Снимки экрана: `dotnet run --project src/tools/Screenshots -- .` → `figures/app`, экспорт документов → `output`.
- Рисунки и отчёт: `python3 tools/prepare_figures.py && python3 tools/build_report.py` → `../ЛР_БД_7-8_Ермаков_АП426.docx`.
