-- ЛР №7–8. Дополнительные триггеры, найденные при тестировании приложения.
-- Триггеры ЛР №6 срабатывали только при добавлении и удалении строк, поэтому изменение строки
-- обходило бизнес-правила: правка количества в составе поставки не меняла остаток на складе,
-- а правка количества в составе заявки не проверялась по остатку.
-- Скрипт выполняется приложением при каждом запуске (CREATE TRIGGER IF NOT EXISTS).

-- Изменение позиции поставки: остаток не должен стать отрицательным
CREATE TRIGGER IF NOT EXISTS trg_delivery_item_bu
BEFORE UPDATE OF quantity, food_product_id ON delivery_item
WHEN (SELECT stock_balance FROM food_product WHERE food_product_id = OLD.food_product_id)
     - OLD.quantity
     + CASE WHEN NEW.food_product_id = OLD.food_product_id THEN NEW.quantity ELSE 0 END < 0
BEGIN
    SELECT RAISE(ABORT, 'Изменение позиции поставки запрещено: остаток продукта на складе станет отрицательным');
END;

-- Изменение позиции поставки: остаток корректируется на разницу, изменение записывается в журнал
CREATE TRIGGER IF NOT EXISTS trg_delivery_item_au
AFTER UPDATE OF quantity, food_product_id ON delivery_item
WHEN NEW.quantity <> OLD.quantity OR NEW.food_product_id <> OLD.food_product_id
BEGIN
    -- прежний продукт: снять старое количество (и добавить новое, если продукт не менялся)
    UPDATE food_product
       SET stock_balance = stock_balance - OLD.quantity
                         + CASE WHEN NEW.food_product_id = OLD.food_product_id THEN NEW.quantity ELSE 0 END
     WHERE food_product_id = OLD.food_product_id;
    INSERT INTO stock_movement_log (food_product_id, delta, stock_after, reason)
    SELECT OLD.food_product_id,
           CASE WHEN NEW.food_product_id = OLD.food_product_id THEN NEW.quantity - OLD.quantity ELSE -OLD.quantity END,
           stock_balance, 'Изменение позиции поставки № ' || NEW.delivery_id
      FROM food_product WHERE food_product_id = OLD.food_product_id;
    -- новый продукт (если в позиции заменили продукт): добавить новое количество
    UPDATE food_product
       SET stock_balance = stock_balance + NEW.quantity
     WHERE food_product_id = NEW.food_product_id AND NEW.food_product_id <> OLD.food_product_id;
    INSERT INTO stock_movement_log (food_product_id, delta, stock_after, reason)
    SELECT NEW.food_product_id, NEW.quantity, stock_balance, 'Изменение позиции поставки № ' || NEW.delivery_id
      FROM food_product WHERE food_product_id = NEW.food_product_id AND NEW.food_product_id <> OLD.food_product_id;
END;

-- Изменение позиции заявки: количество не может превышать остаток продукта (как и при добавлении)
CREATE TRIGGER IF NOT EXISTS trg_request_item_bu
BEFORE UPDATE OF quantity, food_product_id ON request_item
WHEN NEW.quantity > (SELECT stock_balance FROM food_product WHERE food_product_id = NEW.food_product_id)
BEGIN
    SELECT RAISE(ABORT, 'Заявка отклонена: на складе недостаточно продукта');
END;
