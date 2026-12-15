-- ЛР № 7–8. Проверка ограничений целостности базы данных db/restaurant_is.sqlite
-- (NOT NULL, UNIQUE, FOREIGN KEY, CHECK) для таблиц предметной области и служебных таблиц.
-- Скрипт запускается без -bail: каждая некорректная вставка отклоняется с сообщением SQLite,
-- выполнение продолжается. Все изменения выполняются в транзакции и в конце отменяются (ROLLBACK),
-- поэтому рабочая база не изменяется.
-- Запуск: sqlite3 -echo -header -column db/restaurant_is.sqlite < sql/lr78_constraints_test.sql
PRAGMA foreign_keys = ON;
BEGIN;

-- ===== 1. NOT NULL =====
-- 1.1 Ресторан без названия
INSERT INTO restaurant (restaurant_name, street_id, house_room, bank_id, settlement_account, inn, director_name, director_phone)
VALUES (NULL, 1, 'д. 1', 1, '40702810000000000021', '5402000021', 'Тестов Т. Т.', '+79130000021');
-- 1.2 Заявка без даты
INSERT INTO request (restaurant_id, request_date, status_id) VALUES (1, NULL, 2);
-- 1.3 Продукт без цены
INSERT INTO food_product (product_name, unit_id, price, stock_balance, warehouse_id) VALUES ('Соль', 1, NULL, 5, 1);
-- 1.4 Поставка без фактической даты
INSERT INTO delivery (supplier_id, planned_date, actual_date) VALUES (1, '2026-12-01', NULL);
-- 1.5 Работник без пола
INSERT INTO employee (full_name, sex, birth_date, street_id, house_apartment, years_of_service, position_id, profession_id, department_id)
VALUES ('Тестов Иван Иванович', NULL, '2000-01-01', 1, 'кв. 1', 0, 1, 1, 1);
-- 1.6 Пользователь приложения без хеша пароля
INSERT INTO app_user (login, password_hash, full_name) VALUES ('tester', NULL, 'Тестов Т. Т.');

-- ===== 2. UNIQUE =====
-- 2.1 Повторный ИНН ресторана
INSERT INTO restaurant (restaurant_name, street_id, house_room, bank_id, settlement_account, inn, director_name, director_phone)
VALUES ('Дубль ИНН', 1, 'д. 2', 1, '40702810000000000022', '5402000001', 'Тестов Т. Т.', '+79130000022');
-- 2.2 Повторный БИК банка
INSERT INTO bank (bank_name, bik, correspondent_account) VALUES ('Дубль БИК', '044525187', '30101810000000000999');
-- 2.3 Повторный отчёт о выручке ресторана за ту же дату
INSERT INTO revenue_report (report_date, restaurant_id) VALUES ('2026-09-30', 1);
-- 2.4 Повторная позиция заявки
INSERT INTO request_item (request_id, food_product_id, quantity) VALUES (1, 1, 1);
-- 2.5 Логин, отличающийся от существующего только регистром (COLLATE NOCASE)
INSERT INTO app_user (login, password_hash, full_name) VALUES ('ADMIN', 'x', 'Дубль администратора');

-- ===== 3. FOREIGN KEY =====
-- 3.1 Заявка для несуществующего ресторана
INSERT INTO request (restaurant_id, request_date, status_id) VALUES (99, '2026-12-01', 2);
-- 3.2 Продукт на несуществующем складе
INSERT INTO food_product (product_name, unit_id, price, stock_balance, warehouse_id) VALUES ('Соль', 1, 30, 5, 99);
-- 3.3 Право на несуществующий пункт меню
INSERT INTO app_user_right (user_id, menu_id, r, w, e, d) VALUES (2, 999, 1, 0, 0, 0);
-- 3.4 Удаление ресторана, на который ссылаются заявки (ON DELETE RESTRICT)
DELETE FROM restaurant WHERE restaurant_id = 1;

-- ===== 4. CHECK =====
-- 4.1 ИНН из 11 цифр
INSERT INTO restaurant (restaurant_name, street_id, house_room, bank_id, settlement_account, inn, director_name, director_phone)
VALUES ('ИНН 11 цифр', 1, 'д. 3', 1, '40702810000000000023', '54020000023', 'Тестов Т. Т.', '+79130000023');
-- 4.2 Телефон директора начинается с 8
INSERT INTO restaurant (restaurant_name, street_id, house_room, bank_id, settlement_account, inn, director_name, director_phone)
VALUES ('Телефон 8', 1, 'д. 4', 1, '40702810000000000024', '5402000024', 'Тестов Т. Т.', '89130000024');
-- 4.3 Фактическая дата поставки раньше плановой
INSERT INTO delivery (supplier_id, planned_date, actual_date) VALUES (1, '2026-12-05', '2026-12-01');
-- 4.4 Отрицательный остаток продукта
UPDATE food_product SET stock_balance = -1 WHERE food_product_id = 1;
-- 4.5 Количество в позиции заявки равно 0
INSERT INTO request_item (request_id, food_product_id, quantity) VALUES (11, 3, 0);
-- 4.6 Пол работника не «М» и не «Ж»
INSERT INTO employee (full_name, sex, birth_date, street_id, house_apartment, years_of_service, position_id, profession_id, department_id)
VALUES ('Тестов Иван Иванович', 'X', '2000-01-01', 1, 'кв. 1', 0, 1, 1, 1);
-- 4.7 Логин короче 3 символов
INSERT INTO app_user (login, password_hash, full_name) VALUES ('ab', 'x', 'Тестов Т. Т.');
-- 4.8 Право W = 2 (допустимы только 0 и 1)
UPDATE app_user_right SET w = 2 WHERE user_id = 2;
-- 4.9 Пункт меню с DLL, но без функции
INSERT INTO app_menu (parent_id, item_name, dll_name, function_name, sort_order) VALUES (1, 'Тест', 'MISC', NULL, 99);

-- ===== 5. Корректные строки (ожидаемо: добавлены) =====
INSERT INTO restaurant (restaurant_name, street_id, house_room, bank_id, settlement_account, inn, director_name, director_phone)
VALUES ('Ресторан «Проверка»', 1, 'д. 5', 1, '40702810000000000025', '5402000025', 'Тестов Т. Т.', '+79130000025');
INSERT INTO delivery (supplier_id, planned_date, actual_date) VALUES (1, '2026-12-01', '2026-12-01');
INSERT INTO app_user (login, password_hash, full_name) VALUES ('tester', 'x', 'Тестов Т. Т.');
SELECT 'restaurant' AS tbl, restaurant_id AS id, restaurant_name AS name FROM restaurant WHERE inn = '5402000025'
UNION ALL SELECT 'delivery', delivery_id, actual_date FROM delivery WHERE delivery_id = (SELECT max(delivery_id) FROM delivery)
UNION ALL SELECT 'app_user', user_id, login FROM app_user WHERE login = 'tester';

-- Отмена всех изменений: рабочая база остаётся без изменений
ROLLBACK;
SELECT count(*) AS restaurants_after_rollback FROM restaurant;
