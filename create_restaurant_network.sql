-- ЛР №3. Физическая модель «Сеть ресторанов» (27 таблиц).
-- ЛР №4: добавлены ограничения задания 2 (телефоны, порядок дат поставки, состав кадрового события).
-- Запуск: sqlite3 restaurant_network.sqlite < create_restaurant_network.sql
-- В каждом новом подключении к SQLite отдельно включать PRAGMA foreign_keys = ON.
PRAGMA foreign_keys = ON;
BEGIN TRANSACTION;

CREATE TABLE bank (
    bank_id INTEGER PRIMARY KEY,
    bank_name TEXT NOT NULL,
    bik TEXT NOT NULL UNIQUE CHECK (length(bik) = 9),
    correspondent_account TEXT NOT NULL CHECK (length(correspondent_account) = 20)
);
CREATE TABLE street (
    street_id INTEGER PRIMARY KEY,
    city TEXT NOT NULL,
    street_name TEXT NOT NULL,
    UNIQUE (city, street_name)
);
CREATE TABLE unit (
    unit_id INTEGER PRIMARY KEY,
    unit_name TEXT NOT NULL UNIQUE,
    symbol TEXT NOT NULL
);
CREATE TABLE request_status (
    status_id INTEGER PRIMARY KEY,
    status_name TEXT NOT NULL UNIQUE
);
CREATE TABLE legal_form (
    legal_form_id INTEGER PRIMARY KEY,
    ok_028_2012_code TEXT NOT NULL UNIQUE,
    abbreviation TEXT NOT NULL
);
CREATE TABLE profession (
    profession_id INTEGER PRIMARY KEY,
    profession_name TEXT NOT NULL UNIQUE
);
CREATE TABLE specialty (
    specialty_id INTEGER PRIMARY KEY,
    specialty_name TEXT NOT NULL UNIQUE
);
CREATE TABLE qualification (
    qualification_id INTEGER PRIMARY KEY,
    qualification_name TEXT NOT NULL UNIQUE
);
CREATE TABLE personnel_event_type (
    event_type_id INTEGER PRIMARY KEY,
    event_type_name TEXT NOT NULL UNIQUE
);
CREATE TABLE document_type (
    document_type_id INTEGER PRIMARY KEY,
    document_type_name TEXT NOT NULL UNIQUE
);

CREATE TABLE restaurant (
    restaurant_id INTEGER PRIMARY KEY,
    restaurant_name TEXT NOT NULL,
    street_id INTEGER NOT NULL REFERENCES street(street_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    house_room TEXT NOT NULL,
    bank_id INTEGER NOT NULL REFERENCES bank(bank_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    settlement_account TEXT NOT NULL CHECK (length(settlement_account) = 20),
    inn TEXT NOT NULL CHECK (length(inn) IN (10, 12)),
    director_name TEXT NOT NULL,
    director_phone TEXT NOT NULL CHECK (length(director_phone) = 12 AND director_phone GLOB '+7[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]')
);
CREATE TABLE department (
    department_id INTEGER PRIMARY KEY,
    restaurant_id INTEGER NOT NULL REFERENCES restaurant(restaurant_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    department_name TEXT NOT NULL,
    purpose TEXT
);
CREATE TABLE warehouse (
    warehouse_id INTEGER PRIMARY KEY,
    restaurant_id INTEGER REFERENCES restaurant(restaurant_id) ON UPDATE CASCADE ON DELETE RESTRICT
);
CREATE UNIQUE INDEX ux_warehouse_restaurant ON warehouse(restaurant_id) WHERE restaurant_id IS NOT NULL;
CREATE TABLE product_group (
    group_id INTEGER PRIMARY KEY,
    group_name TEXT NOT NULL UNIQUE
);
CREATE TABLE menu_product (
    menu_product_id INTEGER PRIMARY KEY,
    product_name TEXT NOT NULL,
    group_id INTEGER NOT NULL REFERENCES product_group(group_id) ON UPDATE CASCADE ON DELETE RESTRICT
);
CREATE TABLE assortment (
    assortment_id INTEGER PRIMARY KEY,
    restaurant_id INTEGER NOT NULL REFERENCES restaurant(restaurant_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    menu_product_id INTEGER NOT NULL REFERENCES menu_product(menu_product_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    price NUMERIC NOT NULL CHECK (price > 0),
    UNIQUE (restaurant_id, menu_product_id)
);
CREATE TABLE food_product (
    food_product_id INTEGER PRIMARY KEY,
    product_name TEXT NOT NULL,
    unit_id INTEGER NOT NULL REFERENCES unit(unit_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    price NUMERIC NOT NULL CHECK (price > 0),
    stock_balance NUMERIC NOT NULL DEFAULT 0 CHECK (stock_balance >= 0),
    warehouse_id INTEGER NOT NULL REFERENCES warehouse(warehouse_id) ON UPDATE CASCADE ON DELETE RESTRICT
);
CREATE TABLE supplier (
    supplier_id INTEGER PRIMARY KEY,
    supplier_name TEXT NOT NULL,
    legal_form_id INTEGER NOT NULL REFERENCES legal_form(legal_form_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    manager_name TEXT NOT NULL,
    manager_phone TEXT NOT NULL CHECK (length(manager_phone) = 12 AND manager_phone GLOB '+7[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]'),
    street_id INTEGER NOT NULL REFERENCES street(street_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    house_room TEXT NOT NULL,
    bank_id INTEGER NOT NULL REFERENCES bank(bank_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    settlement_account TEXT NOT NULL CHECK (length(settlement_account) = 20),
    inn TEXT NOT NULL CHECK (length(inn) IN (10, 12)),
    sales_phone TEXT
);
CREATE TABLE delivery (
    delivery_id INTEGER PRIMARY KEY,
    supplier_id INTEGER NOT NULL REFERENCES supplier(supplier_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    planned_date TEXT CHECK (planned_date IS NULL OR planned_date GLOB '????-??-??'),
    actual_date TEXT NOT NULL CHECK (actual_date GLOB '????-??-??'),
    CHECK (planned_date IS NULL OR actual_date >= planned_date)
);
CREATE TABLE delivery_item (
    delivery_item_id INTEGER PRIMARY KEY,
    delivery_id INTEGER NOT NULL REFERENCES delivery(delivery_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    food_product_id INTEGER NOT NULL REFERENCES food_product(food_product_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    purchase_price NUMERIC NOT NULL CHECK (purchase_price >= 0),
    quantity NUMERIC NOT NULL CHECK (quantity > 0),
    UNIQUE (delivery_id, food_product_id)
);
CREATE TABLE request (
    request_id INTEGER PRIMARY KEY,
    restaurant_id INTEGER NOT NULL REFERENCES restaurant(restaurant_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    request_date TEXT NOT NULL CHECK (request_date GLOB '????-??-??'),
    status_id INTEGER NOT NULL REFERENCES request_status(status_id) ON UPDATE CASCADE ON DELETE RESTRICT
);
CREATE TABLE request_item (
    request_item_id INTEGER PRIMARY KEY,
    request_id INTEGER NOT NULL REFERENCES request(request_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    food_product_id INTEGER NOT NULL REFERENCES food_product(food_product_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    quantity NUMERIC NOT NULL CHECK (quantity > 0),
    UNIQUE (request_id, food_product_id)
);
CREATE TABLE revenue_report (
    report_id INTEGER PRIMARY KEY,
    report_date TEXT NOT NULL CHECK (report_date GLOB '????-??-??'),
    restaurant_id INTEGER NOT NULL REFERENCES restaurant(restaurant_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    UNIQUE (report_date, restaurant_id)
);
CREATE TABLE revenue_item (
    revenue_item_id INTEGER PRIMARY KEY,
    report_id INTEGER NOT NULL REFERENCES revenue_report(report_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    group_id INTEGER NOT NULL REFERENCES product_group(group_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    unit_id INTEGER NOT NULL REFERENCES unit(unit_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    sales_volume NUMERIC NOT NULL CHECK (sales_volume >= 0),
    revenue NUMERIC NOT NULL CHECK (revenue >= 0),
    UNIQUE (report_id, group_id)
);
CREATE TABLE position (
    position_id INTEGER PRIMARY KEY,
    position_name TEXT NOT NULL,
    okpdtr_2025_code TEXT NOT NULL
);
CREATE TABLE employee (
    employee_id INTEGER PRIMARY KEY,
    full_name TEXT NOT NULL,
    sex TEXT NOT NULL CHECK (sex IN ('М', 'Ж')),
    birth_date TEXT NOT NULL CHECK (birth_date GLOB '????-??-??'),
    street_id INTEGER NOT NULL REFERENCES street(street_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    house_apartment TEXT NOT NULL,
    years_of_service INTEGER NOT NULL CHECK (years_of_service >= 0),
    position_id INTEGER NOT NULL REFERENCES position(position_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    profession_id INTEGER NOT NULL REFERENCES profession(profession_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    specialty_id INTEGER REFERENCES specialty(specialty_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    qualification_id INTEGER REFERENCES qualification(qualification_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    department_id INTEGER NOT NULL REFERENCES department(department_id) ON UPDATE CASCADE ON DELETE RESTRICT
);
CREATE TABLE personnel_event (
    event_id INTEGER PRIMARY KEY,
    employee_id INTEGER NOT NULL REFERENCES employee(employee_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    event_type_id INTEGER NOT NULL REFERENCES personnel_event_type(event_type_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    event_date TEXT NOT NULL CHECK (event_date GLOB '????-??-??'),
    document_type_id INTEGER NOT NULL REFERENCES document_type(document_type_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    document_date TEXT NOT NULL CHECK (document_date GLOB '????-??-??'),
    document_number TEXT NOT NULL,
    termination_reason TEXT,
    new_position_id INTEGER REFERENCES position(position_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    new_department_id INTEGER REFERENCES department(department_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    CHECK (termination_reason IS NULL OR (new_position_id IS NULL AND new_department_id IS NULL))
);

CREATE INDEX ix_food_product_warehouse ON food_product(warehouse_id);
CREATE INDEX ix_delivery_supplier ON delivery(supplier_id);
CREATE INDEX ix_request_restaurant ON request(restaurant_id);
CREATE INDEX ix_employee_department ON employee(department_id);
CREATE INDEX ix_personnel_event_employee ON personnel_event(employee_id);
COMMIT;
