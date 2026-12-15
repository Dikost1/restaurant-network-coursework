-- ЛР №7–8. Служебные таблицы информационной системы «Сеть ресторанов».
-- Структура меню, пользователи, права пользователей на пункты меню, настройки пользователей.
-- Скрипт выполняется приложением при первом запуске (класс DbInitializer), пароли пользователей
-- задаются в коде приложения, т.к. хранятся только в виде хеша PBKDF2-SHA256 с солью.

-- Таблицы безопасности ЛР №6 заменены таблицами app_user / app_user_right.
DROP TABLE IF EXISTS sec_privilege;
DROP TABLE IF EXISTS sec_user;
DROP TABLE IF EXISTS sec_role;

-- Структура меню (рисунок 2 методических указаний)
CREATE TABLE app_menu (
    menu_id       INTEGER PRIMARY KEY,              -- идентификатор пункта меню
    parent_id     INTEGER NOT NULL DEFAULT 0,       -- идентификатор родительского пункта (0 — первый уровень)
    item_name     TEXT    NOT NULL,                 -- имя пункта / подпункта
    dll_name      TEXT,                             -- имя DLL (NULL — пункт имеет подпункты)
    function_name TEXT,                             -- имя функции (класса) в DLL
    sort_order    INTEGER NOT NULL DEFAULT 0,       -- порядок отображения
    CHECK ((dll_name IS NULL) = (function_name IS NULL))
);

-- Зарегистрированные пользователи (рисунок 5): пароль хранится только в виде хеша
CREATE TABLE app_user (
    user_id       INTEGER PRIMARY KEY,
    login         TEXT NOT NULL UNIQUE COLLATE NOCASE CHECK (length(login) BETWEEN 3 AND 32),
    password_hash TEXT NOT NULL,                    -- формат: pbkdf2-sha256$итерации$соль$хеш
    full_name     TEXT NOT NULL,
    position      TEXT,
    is_admin      INTEGER NOT NULL DEFAULT 0 CHECK (is_admin IN (0, 1)),
    password_changed_at TEXT
);

-- Права пользователя на пункты меню (рисунок 7): R — читать, W — писать, E — редактировать, D — удалять
CREATE TABLE app_user_right (
    user_id INTEGER NOT NULL REFERENCES app_user(user_id) ON UPDATE CASCADE ON DELETE CASCADE,
    menu_id INTEGER NOT NULL REFERENCES app_menu(menu_id) ON UPDATE CASCADE ON DELETE CASCADE,
    r INTEGER NOT NULL DEFAULT 1 CHECK (r IN (0, 1)),
    w INTEGER NOT NULL DEFAULT 0 CHECK (w IN (0, 1)),
    e INTEGER NOT NULL DEFAULT 0 CHECK (e IN (0, 1)),
    d INTEGER NOT NULL DEFAULT 0 CHECK (d IN (0, 1)),
    PRIMARY KEY (user_id, menu_id)
);

-- Персональные настройки интерфейса (пункт «Разное → Настройка»)
CREATE TABLE app_user_setting (
    user_id INTEGER NOT NULL REFERENCES app_user(user_id) ON UPDATE CASCADE ON DELETE CASCADE,
    setting_key   TEXT NOT NULL,
    setting_value TEXT,
    PRIMARY KEY (user_id, setting_key)
);

INSERT INTO app_menu (menu_id, parent_id, item_name, dll_name, function_name, sort_order) VALUES
 (1,  0, 'Разное',                         NULL,    NULL,              1),
 (2,  1, 'Настройка',                      'MISC',  'Settings',        1),
 (3,  1, 'Сменить пароль',                 'MISC',  'ChangePassword',  2),
 (4,  1, 'Пользователи и права',           'MISC',  'Users',           3),

 (10, 0, 'Справочники',                    NULL,    NULL,              2),
 (11, 10, 'Банки',                         'REFER', 'Banks',           1),
 (12, 10, 'Улицы',                         'REFER', 'Streets',         2),
 (13, 10, 'Единицы измерения',             'REFER', 'Units',           3),
 (14, 10, 'Группы продукции',              'REFER', 'ProductGroups',   4),
 (15, 10, 'Статусы заявок',                'REFER', 'RequestStatuses', 5),
 (16, 10, 'Организационно-правовые формы', 'REFER', 'LegalForms',      6),
 (17, 10, 'Должности',                     'REFER', 'Positions',       7),
 (18, 10, 'Профессии',                     'REFER', 'Professions',     8),
 (19, 10, 'Специальности',                 'REFER', 'Specialties',     9),
 (20, 10, 'Квалификации',                  'REFER', 'Qualifications', 10),
 (21, 10, 'Виды кадровых мероприятий',     'REFER', 'EventTypes',     11),
 (22, 10, 'Виды документов',               'REFER', 'DocumentTypes',  12),

 (30, 0, 'Рестораны',                      NULL,    NULL,              3),
 (31, 30, 'Рестораны сети',                'DATA',  'Restaurants',     1),
 (32, 30, 'Подразделения',                 'DATA',  'Departments',     2),
 (33, 30, 'Блюда меню',                    'DATA',  'MenuProducts',    3),
 (34, 30, 'Ассортимент ресторанов',        'DATA',  'Assortment',      4),
 (35, 30, 'Отчёты о выручке',              'DATA',  'RevenueReports',  5),

 (40, 0, 'Склад и закупки',                NULL,    NULL,              4),
 (41, 40, 'Склады',                        'DATA',  'Warehouses',      1),
 (42, 40, 'Продукты питания',              'DATA',  'FoodProducts',    2),
 (43, 40, 'Поставщики',                    'DATA',  'Suppliers',       3),
 (44, 40, 'Поставки',                      'DATA',  'Deliveries',      4),
 (45, 40, 'Заявки ресторанов',             'DATA',  'Requests',        5),
 (46, 40, 'Журнал движения продуктов',     'DATA',  'StockLog',        6),

 (50, 0, 'Кадры',                          NULL,    NULL,              5),
 (51, 50, 'Работники',                     'DATA',  'Employees',       1),
 (52, 50, 'Кадровые мероприятия',          'DATA',  'PersonnelEvents', 2),
 (53, 50, 'Архив уволенных',               'DATA',  'EmployeeArchive', 3),

 (60, 0, 'Документы',                      NULL,    NULL,              6),
 (61, 60, 'Накладная на поставку',         'DOCS',  'DeliveryNote',    1),
 (62, 60, 'Заявка ресторана на продукты',  'DOCS',  'RequestDocument', 2),
 (63, 60, 'Выручка ресторанов за период',  'DOCS',  'RevenueSummary',  3),
 (64, 60, 'Остатки продуктов на складах',  'DOCS',  'StockBalance',    4),
 (65, 60, 'Личная карточка работника',     'DOCS',  'EmployeeCard',    5),
 (66, 60, 'Произвольный запрос',           'DOCS',  'FreeQuery',       6),

 (70, 0, 'Справка',                        NULL,    NULL,              7),
 (71, 70, 'Содержание',                    'HELP',  'Contents',        1),
 (72, 70, 'О программе',                   'HELP',  'About',           2),

 (80, 0, 'Выход',                          'APP',   'Logout',          8);
