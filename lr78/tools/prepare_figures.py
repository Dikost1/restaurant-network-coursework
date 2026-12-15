"""Подготовка рисунков отчёта: рамка окна с заголовком для снимков экрана, схема архитектуры, схема служебных таблиц."""
import json, os, sys
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
APP = os.path.join(ROOT, 'figures', 'app')
OUT = os.path.join(ROOT, 'figures', 'report')
os.makedirs(OUT, exist_ok=True)
FONT = '/System/Library/Fonts/Supplemental/Arial.ttf'
FONTB = '/System/Library/Fonts/Supplemental/Arial Bold.ttf'
MONO = '/System/Library/Fonts/Supplemental/Courier New.ttf'
S = 2  # масштаб для чёткости

def font(size, bold=False, mono=False):
    return ImageFont.truetype(MONO if mono else (FONTB if bold else FONT), size)

def frame(name, title):
    im = Image.open(os.path.join(APP, name + '.png')).convert('RGB')
    w, h = im.size
    bar = 30
    out = Image.new('RGB', (w + 2, h + bar + 2), '#9aa3ad')
    d = ImageDraw.Draw(out)
    d.rectangle([1, 1, w, bar], fill='#ECEEF1')
    for i, c in enumerate(['#FF5F57', '#FEBC2E', '#28C840']):
        d.ellipse([12 + i * 20, 9, 24 + i * 20, 21], fill=c)
    f = font(14)
    tw = d.textlength(title, font=f)
    d.text(((w - tw) / 2, 7), title, fill='#333', font=f)
    out.paste(im, (1, bar + 1))
    out.save(os.path.join(OUT, name + '.png'))

meta = json.load(open(os.path.join(APP, 'index.json'), encoding='utf-8'))
for m in meta:
    frame(m['name'], m['title'])

# ---------- Схема архитектуры ----------
def box(d, x, y, w, h, title, lines, fill='#E7EEF6', edge='#2F5D8A', tf=None):
    d.rounded_rectangle([x, y, x + w, y + h], radius=10 * S, fill=fill, outline=edge, width=2 * S)
    d.text((x + 12 * S, y + 8 * S), title, fill='#1F3B57', font=tf or font(15 * S, True))
    for i, l in enumerate(lines):
        d.text((x + 12 * S, y + (32 + i * 19) * S), l, fill='#222', font=font(12 * S))

def arrow(d, x1, y1, x2, y2, label=None, dash=False):
    import math
    if dash:
        n = int(math.hypot(x2 - x1, y2 - y1) // (10 * S))
        for i in range(0, n, 2):
            a, b = i / n, min((i + 1) / n, 1)
            d.line([x1 + (x2 - x1) * a, y1 + (y2 - y1) * a, x1 + (x2 - x1) * b, y1 + (y2 - y1) * b], fill='#444', width=2 * S)
    else:
        d.line([x1, y1, x2, y2], fill='#444', width=2 * S)
    ang = math.atan2(y2 - y1, x2 - x1)
    L = 12 * S
    d.polygon([(x2, y2), (x2 - L * math.cos(ang - 0.4), y2 - L * math.sin(ang - 0.4)), (x2 - L * math.cos(ang + 0.4), y2 - L * math.sin(ang + 0.4))], fill='#444')
    if label:
        d.text(((x1 + x2) / 2 + 6 * S, (y1 + y2) / 2 - 18 * S), label, fill='#444', font=font(11 * S))

W, H = 1200 * S, 640 * S
im = Image.new('RGB', (W, H), 'white')
d = ImageDraw.Draw(im)
box(d, 40 * S, 30 * S, 360 * S, 150 * S, 'RestaurantIS (головной модуль, EXE)',
    ['LoginWindow — аутентификация', 'MainWindow — меню по app_menu и правам', 'ModuleLoader — Assembly.LoadFrom', 'выход из профиля (APP.Logout)'], fill='#FFF4E5', edge='#C77700')
box(d, 440 * S, 30 * S, 330 * S, 150 * S, 'RestaurantIS.Core.dll (ядро)',
    ['Db — доступ к SQLite (ADO.NET)', 'Session, Rights (R/W/E/D), PasswordHasher', 'IModuleCommand, ModuleContext', 'TableWindow, EditWindow, ResultGrid'])
box(d, 820 * S, 30 * S, 340 * S, 150 * S, 'restaurant_is.sqlite (SQLite)',
    ['27 таблиц предметной области', 'app_menu, app_user, app_user_right,', 'app_user_setting', 'триггеры и представления ЛР 5–6'], fill='#EEF7EE', edge='#2E7D32')
mods = [('REFER.dll', ['Справочники (12)', 'Banks, Streets, Units…']),
        ('DATA.dll', ['Основные таблицы (14)', 'Restaurants, Deliveries…']),
        ('DOCS.dll', ['Документы (6)', 'DeliveryNote, FreeQuery…']),
        ('MISC.dll', ['Разное', 'Settings, ChangePassword, Users']),
        ('HELP.dll', ['Справка', 'Contents, About'])]
for i, (t, l) in enumerate(mods):
    x = (40 + i * 228) * S
    box(d, x, 380 * S, 208 * S, 100 * S, t, l, fill='#F3EEF9', edge='#6A4C93')
    arrow(d, 220 * S, 180 * S, x + 104 * S, 380 * S, None, dash=True)
    arrow(d, x + 104 * S, 380 * S, 605 * S, 180 * S)
arrow(d, 400 * S, 100 * S, 440 * S, 100 * S)
arrow(d, 770 * S, 100 * S, 820 * S, 100 * S)
arrow(d, 40 * S, 530 * S, 110 * S, 530 * S, dash=True)
d.text((125 * S, 520 * S), 'явная загрузка модуля во время выполнения: имя DLL и имя функции (класса) берутся из таблицы app_menu', fill='#333', font=font(13 * S))
arrow(d, 40 * S, 558 * S, 110 * S, 558 * S)
d.text((125 * S, 548 * S), 'ссылка на этапе компиляции (модули используют только ядро; головной модуль не ссылается на модули)', fill='#333', font=font(13 * S))
d.text((40 * S, 576 * S), 'Модули лежат в подпапке Modules; функция модуля — класс, реализующий IModuleCommand.Execute(ModuleContext)', fill='#333', font=font(13 * S))
im.save(os.path.join(OUT, 'arch.png'))

# ---------- Служебные таблицы ----------
def table(d, x, y, name, cols, w=330 * S):
    rh = 24 * S
    d.rectangle([x, y, x + w, y + rh + 4 * S], fill='#D9E5F2', outline='#222', width=2 * S)
    d.text((x + 10 * S, y + 5 * S), name, fill='#111', font=font(14 * S, True))
    yy = y + rh + 4 * S
    for c in cols:
        d.rectangle([x, yy, x + w, yy + rh], fill='white', outline='#222', width=1 * S)
        d.text((x + 10 * S, yy + 4 * S), c, fill='#111', font=font(12 * S))
        yy += rh
    d.rectangle([x, y, x + w, yy], outline='#222', width=2 * S)
    return yy

W, H = 1180 * S, 470 * S
im = Image.new('RGB', (W, H), 'white')
d = ImageDraw.Draw(im)
table(d, 20 * S, 20 * S, 'app_menu (структура меню)', ['menu_id : INTEGER  PK', 'parent_id : INTEGER (0 — корень)', 'item_name : TEXT', 'dll_name : TEXT  NULL', 'function_name : TEXT  NULL', 'sort_order : INTEGER'])
table(d, 830 * S, 20 * S, 'app_user (пользователи)', ['user_id : INTEGER  PK', 'login : TEXT  UNIQUE', 'password_hash : TEXT (PBKDF2)', 'full_name : TEXT', 'position : TEXT', 'is_admin : INTEGER (0/1)', 'password_changed_at : TEXT'])
table(d, 425 * S, 20 * S, 'app_user_right (права)', ['user_id : INTEGER  PK, FK', 'menu_id : INTEGER  PK, FK', 'r : INTEGER (чтение)', 'w : INTEGER (запись)', 'e : INTEGER (изменение)', 'd : INTEGER (удаление)'], w=330 * S)
table(d, 830 * S, 280 * S, 'app_user_setting (настройки)', ['user_id : INTEGER  PK, FK', 'setting_key : TEXT  PK', 'setting_value : TEXT'])
arrow(d, 425 * S, 84 * S, 350 * S, 60 * S, None)
arrow(d, 755 * S, 60 * S, 830 * S, 60 * S, None)
arrow(d, 960 * S, 280 * S, 960 * S, 222 * S, None)
d.text((30 * S, 210 * S), 'parent_id содержит menu_id родительского пункта;', fill='#444', font=font(12 * S))
d.text((30 * S, 230 * S), 'значение 0 — пункт первого уровня (без родителя)', fill='#444', font=font(12 * S))
d.text((30 * S, 400 * S), 'Стрелка — внешний ключ (ON DELETE CASCADE). Пароль хранится только в виде строки', fill='#333', font=font(13 * S))
d.text((30 * S, 424 * S), '«pbkdf2-sha256$итерации$соль$хеш»; права R, W, E, D задаются на каждый пункт меню для каждого пользователя.', fill='#333', font=font(13 * S))
im.save(os.path.join(OUT, 'service_tables.png'))
print('ok', len(meta))
