"""Сборка пояснительной записки к курсовой работе «Сеть ресторанов» (python-docx).

Оформление — ГОСТ 7.32-2017 и чек-лист кафедры: Times New Roman 14, интервал 1,5, абзацный отступ 1,25 см,
поля 30/15/20/20 мм, номера страниц внизу по центру (титульный лист считается, но не нумеруется),
заголовки — стили «Заголовок 1/2/3», автособираемое оглавление (поле TOC), ссылки на источники
нумеруются в порядке первого упоминания, рисунки/таблицы/формулы — сквозная нумерация.
Документ собирается в два прохода: первый проход вычисляет номера рисунков, на которые есть ссылки «вперёд».
Запуск: python3 kr/build_kr.py
"""
import copy, json, os, re, sqlite3
import docx
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK, WD_TAB_ALIGNMENT, WD_TAB_LEADER
from docx.oxml import OxmlElement, parse_xml
from docx.oxml.ns import qn
from docx.shared import Cm, Pt, RGBColor
from docx.text.paragraph import Paragraph
from PIL import Image

KR = os.path.dirname(os.path.abspath(__file__))
BD = os.path.dirname(KR)
LR78 = os.path.join(BD, 'lr78')
TEMPLATE = os.path.join(BD, 'lr6', 'ЛР_БД_6_Ермаков_АП426.docx')
PAGES_JSON = os.path.join(KR, 'build', 'toc_pages.json')   # номера страниц, полученные из Word (render.sh)
OUT = os.path.join(BD, 'КР_БД_Ермаков_АП426.docx')
FIG = os.path.join(LR78, 'figures', 'report')
DB = os.path.join(LR78, 'db', 'restaurant_is.sqlite')
TNR = 'Times New Roman'

con = sqlite3.connect(DB)

# ----------------------------------------------------------------------------------------------
# Источники (ГОСТ 7.1-2003). Номер присваивается при первой ссылке [@ключ] в тексте.
ACC = '(дата обращения: 14.12.2026)'
SOURCES = {
    'mu_kr': 'Астапчук, В. А. Базы данных : методические указания к выполнению курсовой работы для обучающихся по направлениям 09.03.01 «Информатика и вычислительная техника» и 09.03.03 «Прикладная информатика» / В. А. Астапчук ; Новосиб. гос. техн. ун-т. – Новосибирск : НГТУ, 2024. – 80 с.',
    'mu_app': 'Разработка приложений, работающих с базой данных : методические указания к курсовой работе по дисциплине «Базы данных» / Новосиб. гос. техн. ун-т, каф. АСУ. – Новосибирск : НГТУ, 2024. – 6 с.',
    'gost732': 'ГОСТ 7.32-2017. Система стандартов по информации, библиотечному и издательскому делу. Отчет о научно-исследовательской работе. Структура и правила оформления : межгосударственный стандарт : издание официальное : введен впервые : дата введения 2018-07-01. – Москва : Стандартинформ, 2017. – 27 с.',
    'date': 'Дейт, К. Дж. Введение в системы баз данных / К. Дж. Дейт ; пер. с англ. – 8-е изд. – Москва : Вильямс, 2005. – 1328 с.',
    'kuzn': 'Кузнецов, С. Д. Основы баз данных : учебное пособие / С. Д. Кузнецов. – 2-е изд., испр. – Москва : Интернет-Университет Информационных Технологий ; БИНОМ. Лаборатория знаний, 2007. – 484 с.',
    'kiril': 'Кириллов, В. В. Введение в реляционные базы данных / В. В. Кириллов, Г. Ю. Громов. – Санкт-Петербург : БХВ-Петербург, 2009. – 464 с.',
    'idef1x': 'FIPS PUB 184. Integration Definition for Information Modeling (IDEF1X) [Электронный ресурс]. – Gaithersburg : National Institute of Standards and Technology, 1993. – URL: https://nvlpubs.nist.gov/nistpubs/Legacy/FIPS/fipspub184.pdf ' + ACC + '.',
    'gost34320': 'ГОСТ 34.320-96. Информационные технологии. Система стандартов по базам данных. Концепции и терминология для концептуальной схемы и информационной базы : межгосударственный стандарт : издание официальное : дата введения 2001-07-01. – Москва : ИПК Издательство стандартов, 2001. – 46 с.',
    'demakhin': 'Демахин, И. А. Сравнительный анализ систем управления базами данных с открытым исходным кодом / И. А. Демахин ; науч. рук. Г. А. Алексеева // Россия молодая : сборник материалов XIV Всероссийской научно-практической конференции молодых ученых, 19–22 апреля 2022 г. – Кемерово : КузГТУ, 2022. – С. 031513.1–031513.7.',
    'korchagin': 'Корчагин, П. А. Сравнительный анализ PostgreSQL, MySQL и SQLite при разработке небольших веб-приложений / П. А. Корчагин, Э. Г. Ахметшина // Оригинальные исследования. – 2026. – Т. 16, № 6. – С. 349–357.',
    'bakhmat': 'Бахмат, А. М. Сравнительный анализ популярных реляционных систем управления базами данных на основе статистических показателей / А. М. Бахмат ; науч. рук. А. В. Жвакина // 62-я научная конференция аспирантов, магистрантов и студентов БГУИР : сборник тезисов докладов. – Минск : БГУИР, 2026. – С. 153–155.',
    'sqlite_when': 'Appropriate Uses For SQLite [Электронный ресурс] / SQLite Consortium. – URL: https://www.sqlite.org/whentouse.html ' + ACC + '.',
    'sqlite_auth': 'Compile-Time Authorization Callbacks [Электронный ресурс] / SQLite Consortium. – URL: https://www.sqlite.org/c3ref/set_authorizer.html ' + ACC + '.',
    'cherepanov': 'Черепанов, П. В. Сравнение технических средств для создания настольных приложений / П. В. Черепанов ; науч. рук. А. А. Тайлакова // Информационные технологии в строительных, социальных и экономических системах : сборник материалов конференции. – Кемерово : КузГТУ, 2024. – С. 226–227.',
    'milich': 'Milichiewicz, R. Comparative analysis of cross-platform application development tools in terms of operating system integration / R. Milichiewicz, M. Badurowicz // Journal of Computer Sciences Institute. – 2025. – Vol. 36. – P. 357–364. – DOI: 10.35784/jcsi.7831.',
    'avalonia': 'Avalonia UI Documentation [Электронный ресурс] / AvaloniaUI OÜ. – URL: https://docs.avaloniaui.net/ ' + ACC + '.',
    'winforms': 'Desktop Guide (Windows Forms .NET) [Электронный ресурс] / Microsoft. – URL: https://learn.microsoft.com/dotnet/desktop/winforms/overview/ ' + ACC + '.',
    'wpf': 'Desktop Guide (WPF .NET) [Электронный ресурс] / Microsoft. – URL: https://learn.microsoft.com/dotnet/desktop/wpf/overview/ ' + ACC + '.',
    'maui': 'What is .NET MAUI? [Электронный ресурс] / Microsoft. – URL: https://learn.microsoft.com/dotnet/maui/what-is-maui ' + ACC + '.',
    'qt': 'Qt Documentation [Электронный ресурс] / The Qt Company. – URL: https://doc.qt.io/ ' + ACC + '.',
    'electron': 'Electron Documentation [Электронный ресурс] / OpenJS Foundation. – URL: https://www.electronjs.org/docs/latest/ ' + ACC + '.',
    'so_survey': 'Stack Overflow Developer Survey 2024 [Электронный ресурс] / Stack Overflow. – URL: https://survey.stackoverflow.co/2024/ ' + ACC + '.',
    'loadfrom': 'Assembly.LoadFrom Method [Электронный ресурс] / Microsoft. – URL: https://learn.microsoft.com/dotnet/api/system.reflection.assembly.loadfrom ' + ACC + '.',
    'mds': 'Microsoft.Data.Sqlite overview [Электронный ресурс] / Microsoft. – URL: https://learn.microsoft.com/dotnet/standard/data/sqlite/ ' + ACC + '.',
    'rider': 'JetBrains Rider: Cross-platform .NET IDE [Электронный ресурс] / JetBrains. – URL: https://www.jetbrains.com/rider/ ' + ACC + '.',
    'rfc8018': 'Moriarty, K. PKCS #5: Password-Based Cryptography Specification. Version 2.1 : RFC 8018 [Электронный ресурс] / K. Moriarty, B. Kaliski, A. Rusch. – IETF, 2017. – URL: https://datatracker.ietf.org/doc/html/rfc8018 ' + ACC + '.',
    'headless': 'Headless Testing [Электронный ресурс] / AvaloniaUI OÜ. – URL: https://docs.avaloniaui.net/docs/concepts/headless/ ' + ACC + '.',
    'gost15910': 'ГОСТ Р ИСО/МЭК 15910-2002. Информационная технология. Процесс создания документации пользователя программного средства : государственный стандарт Российской Федерации : издание официальное : дата введения 2003-07-01. – Москва : Госстандарт России, 2003. – 49 с.',
}


class State:
    """Счётчики одного прохода сборки."""
    def __init__(self, prev=None):
        self.fig = 0
        self.tab = 0
        self.frm = 0
        self.app = None          # буква текущего приложения или None
        self.app_fig = 0
        self.app_tab = 0
        self.fignum = {}         # имя рисунка -> строковый номер
        self.prev = prev.fignum if prev else {}
        self.src_order = []      # ключи источников в порядке первой ссылки
        self.apps = []
        self.n_fig_total = 0
        self.n_tab_total = 0


S = None
doc = None


# ----------------------------------------------------------------------------------------------
# Вспомогательные функции оформления
def set_run_font(r, size=14, bold=None, italic=None, name=TNR):
    r.font.name = name
    rpr = r._r.get_or_add_rPr()
    rf = rpr.find(qn('w:rFonts'))
    if rf is None:
        rf = OxmlElement('w:rFonts'); rpr.insert(0, rf)
    for a in ('w:ascii', 'w:hAnsi', 'w:eastAsia', 'w:cs'):
        rf.set(qn(a), name)
    r.font.size = Pt(size)
    r.font.color.rgb = RGBColor(0, 0, 0)
    if bold is not None:
        r.font.bold = bold
    if italic is not None:
        r.font.italic = italic


def cite(text):
    """[@a] и [@a,@b] заменяются номерами источников в порядке первого упоминания."""
    def rep(m):
        keys = [k.strip().lstrip('@') for k in m.group(1).split(',')]
        nums = []
        for k in keys:
            assert k in SOURCES, k
            if k not in S.src_order:
                S.src_order.append(k)
            nums.append(S.src_order.index(k) + 1)
        return '[' + ', '.join(map(str, nums)) + ']'
    return re.sub(r'\[(@[^\]]+)\]', rep, text)


def figref(name):
    """Номер рисунка (в т. ч. ещё не вставленного — берётся из первого прохода)."""
    return S.fignum.get(name) or S.prev.get(name) or '?'


def expand(text):
    text = cite(text)
    return re.sub(r'\{fig:([\w]+)\}', lambda m: figref(m.group(1)), text)


def add_inline(p, text, size=14):
    """**текст** — полужирный, //текст// — курсив."""
    text = expand(text)
    for part in re.split(r'(\*\*[^*]+\*\*|//[^/]+//|_\{[^}]+\})', text):
        if not part:
            continue
        if part.startswith('_{'):
            r = p.add_run(part[2:-1]); set_run_font(r, size, italic=True); r.font.subscript = True
        elif part.startswith('**'):
            set_run_font(p.add_run(part[2:-2]), size, bold=True)
        elif part.startswith('//'):
            set_run_font(p.add_run(part[2:-2]), size, italic=True)
        else:
            set_run_font(p.add_run(part), size)


def fmt(p, align='justify', indent=True, keep=False, line=1.5, before=0, after=0, page_break=False):
    pf = p.paragraph_format
    p.alignment = {'justify': WD_ALIGN_PARAGRAPH.JUSTIFY, 'center': WD_ALIGN_PARAGRAPH.CENTER,
                   'left': WD_ALIGN_PARAGRAPH.LEFT}[align]
    pf.first_line_indent = Cm(1.25) if indent else Cm(0)
    pf.left_indent = Cm(0)
    pf.right_indent = Cm(0)
    pf.line_spacing = line
    pf.space_before = Pt(before)
    pf.space_after = Pt(after)
    pf.keep_with_next = keep
    if page_break:
        pf.page_break_before = True
    return p


def para(text='', align='justify', indent=True, keep=False, size=14):
    if text.startswith('где '):          # пояснение к формуле — без абзацного отступа
        indent = False
    p = doc.add_paragraph(style='Normal')
    add_inline(p, text, size)
    return fmt(p, align, indent, keep)


def heading(text, level, structural=False):
    p = doc.add_paragraph(style=f'Heading {level}')
    r = p.add_run(text)
    set_run_font(r, 14, bold=True)
    if structural:
        fmt(p, 'center', indent=False, keep=True, page_break=True)
    else:
        fmt(p, 'left', indent=True, keep=True, page_break=(level == 1))
    return p


def struct(text):
    """Структурный элемент (ВВЕДЕНИЕ, ЗАКЛЮЧЕНИЕ…): по центру, прописными, полужирный, с новой страницы."""
    return heading(text.upper(), 1, structural=True)


def h1(text):
    return heading(text, 1)


def h2(text):
    return heading(text, 2)


def h3(text):
    return heading(text, 3)


def items(lines, numbered=False, sentences=False):
    """Перечисление: тире или «1)». Знаки препинания расставляются по правилам чек-листа:
    простое перечисление — запятые, сложное (запятые внутри пунктов) — точки с запятой, предложения — точки."""
    complex_ = any(',' in l for l in lines)
    for i, l in enumerate(lines):
        l = l.rstrip(' .;,')
        if sentences:
            end = '.'
        else:
            end = '.' if i == len(lines) - 1 else (';' if complex_ else ',')
        m = f'{i + 1})' if numbered else '–'
        para(f'{m} {l}{end}')


def picture_par(path, width_cm):
    p = doc.add_paragraph(style='Normal')
    fmt(p, 'center', indent=False, keep=True, line=1.0)
    p.add_run().add_picture(path, width=Cm(width_cm))
    return p


def figure(name, caption, width_cm=None):
    S.fig += 1
    num = str(S.fig)
    S.n_fig_total += 1
    S.fignum[name] = num
    path = os.path.join(FIG, name + '.png')
    w_px = Image.open(path).size[0]
    if width_cm is None:
        width_cm = max(8.0, min(16.5, w_px * 0.0145))
    picture_par(path, width_cm)
    para(f'Рисунок {num} – {caption}', align='center', indent=False)
    return num


def next_fig(k=0):
    return str(S.fig + 1 + k)


def next_tab(k=0):
    return str(S.tab + 1 + k)


def set_borders(t):
    pr = t._tbl.tblPr
    borders = OxmlElement('w:tblBorders')
    for b in ('top', 'left', 'bottom', 'right', 'insideH', 'insideV'):
        e = OxmlElement(f'w:{b}')
        e.set(qn('w:val'), 'single'); e.set(qn('w:sz'), '4'); e.set(qn('w:space'), '0'); e.set(qn('w:color'), '000000')
        borders.append(e)
    pr.append(borders)


def cell_text(cell, text, size, bold=False, align='left'):
    cell.text = ''
    p = cell.paragraphs[0]
    if bold:
        set_run_font(p.add_run(expand(text)), size, bold=True)
    else:
        add_inline(p, str(text), size)
    fmt(p, align, indent=False, line=1.0)


def table(caption, headers, rows, widths, size=12):
    """Таблица целиком на одной странице (строки не разрываются и «держатся» вместе),
    поэтому надпись «Продолжение таблицы» не требуется."""
    S.tab += 1
    num = str(S.tab)
    S.n_tab_total += 1
    para(f'Таблица {num} – {caption}', align='left', indent=False, keep=True)
    t = doc.add_table(rows=1, cols=len(headers))
    t.style = doc.styles['Table Grid']
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    set_borders(t)
    for i, h in enumerate(headers):
        cell_text(t.rows[0].cells[i], h, size, bold=True, align='center')
    for row in rows:
        cells = t.add_row().cells
        for i, v in enumerate(row):
            cell_text(cells[i], v, size)
    for ri, row in enumerate(t.rows):
        trPr = row._tr.get_or_add_trPr()
        cs = OxmlElement('w:cantSplit'); cs.set(qn('w:val'), 'true'); trPr.append(cs)
        for i, cell in enumerate(row.cells):
            cell.width = Cm(widths[i])
            for p in cell.paragraphs:
                p.paragraph_format.keep_with_next = ri < len(t.rows) - 1
    # пустая строка после таблицы
    para('', indent=False)
    return num


def listing(text, size=10):
    """Текст программы в приложении: моноширинный шрифт, одинарный интервал."""
    for line in text.rstrip('\n').split('\n'):
        p = doc.add_paragraph(style='Normal')
        fmt(p, 'left', indent=False, line=1.0)
        r = p.add_run(line.replace('\t', '    ') if line else ' ')
        set_run_font(r, size, name='Courier New')


# ----- формулы (OMML) -------------------------------------------------------------------------
MNS = 'xmlns:m="http://schemas.openxmlformats.org/officeDocument/2006/math" ' \
      'xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"'


def mr(t, plain=False):
    sty = '<m:rPr><m:sty m:val="p"/></m:rPr>' if plain else ''
    t = t.replace('&', '&amp;').replace('<', '&lt;').replace('>', '&gt;')
    return (f'<m:r>{sty}<w:rPr><w:rFonts w:ascii="Cambria Math" w:hAnsi="Cambria Math"/>'
            f'<w:sz w:val="28"/></w:rPr><m:t xml:space="preserve">{t}</m:t></m:r>')


def msub(base, sub):
    return f'<m:sSub><m:e>{base}</m:e><m:sub>{sub}</m:sub></m:sSub>'


def mfrac(num, den):
    return f'<m:f><m:num>{num}</m:num><m:den>{den}</m:den></m:f>'


def msum(lower, upper, body):
    return (f'<m:nary><m:naryPr><m:chr m:val="∑"/><m:limLoc m:val="undOvr"/></m:naryPr>'
            f'<m:sub>{lower}</m:sub><m:sup>{upper}</m:sup><m:e>{body}</m:e></m:nary>')


def formula(omml):
    """Формула по центру строки, номер — справа в круглых скобках."""
    S.frm += 1
    p = doc.add_paragraph(style='Normal')
    fmt(p, 'left', indent=False, line=1.5, before=6, after=6)
    ts = p.paragraph_format.tab_stops
    ts.add_tab_stop(Cm(8.25), WD_TAB_ALIGNMENT.CENTER)
    ts.add_tab_stop(Cm(16.5), WD_TAB_ALIGNMENT.RIGHT)
    set_run_font(p.add_run('\t'), 14)
    p._p.append(parse_xml(f'<m:oMath {MNS}>{omml}</m:oMath>'))
    set_run_font(p.add_run(f'\t({S.frm})'), 14)
    return S.frm


def next_frm(k=0):
    return S.frm + 1 + k


def appendix(letter, title):
    S.app = letter
    S.app_fig = 0
    S.app_tab = 0
    S.apps.append(letter)
    p = doc.add_paragraph(style='Heading 1')
    set_run_font(p.add_run(f'ПРИЛОЖЕНИЕ {letter}'), 14, bold=True)
    p.add_run().add_break(WD_BREAK.LINE)
    set_run_font(p.add_run(title), 14, bold=True)
    fmt(p, 'center', indent=False, keep=True, page_break=True)


def field_run(p, instr, placeholder, size=14):
    r = p.add_run(); b = OxmlElement('w:fldChar'); b.set(qn('w:fldCharType'), 'begin'); r._r.append(b)
    r = p.add_run(); it = OxmlElement('w:instrText'); it.set(qn('xml:space'), 'preserve'); it.text = f' {instr} '; r._r.append(it)
    r = p.add_run(); s = OxmlElement('w:fldChar'); s.set(qn('w:fldCharType'), 'separate'); r._r.append(s)
    r = p.add_run(placeholder); set_run_font(r, size)
    r = p.add_run(); e = OxmlElement('w:fldChar'); e.set(qn('w:fldCharType'), 'end'); r._r.append(e)


def src(rel):
    with open(os.path.join(BD, rel), encoding='utf-8') as f:
        return f.read()


# ----------------------------------------------------------------------------------------------
def setup_document():
    d = docx.Document(TEMPLATE)
    body = d.element.body
    # титульный лист (элементы 0–20) сохраняется, остальное удаляется
    for el in list(body)[22:]:
        if el.tag != qn('w:sectPr'):
            body.remove(el)
    # удалить хвостовые пустые абзацы титульного листа, оставив отступ до таблицы подписей
    repl = {'по лабораторной работе № 6': 'по курсовой работе',
            '«Операторы DCL и TCL. Триггеры»': '«Разработка информационной системы „Сеть ресторанов“»'}
    for p in d.paragraphs[:12]:
        full = p.text
        if full in repl:
            for r in p.runs[1:]:
                r.text = ''
            p.runs[0].text = repl[full]
    # стили
    st = d.styles['Normal']
    st.font.name = TNR; st.font.size = Pt(14); st.font.color.rgb = RGBColor(0, 0, 0)
    rpr = st.element.get_or_add_rPr()
    rf = rpr.find(qn('w:rFonts'))
    if rf is None:
        rf = OxmlElement('w:rFonts'); rpr.insert(0, rf)
    for a in list(rf.attrib):
        del rf.attrib[a]
    for a in ('w:ascii', 'w:hAnsi', 'w:eastAsia', 'w:cs'):
        rf.set(qn(a), TNR)
    pf = st.paragraph_format
    pf.first_line_indent = Cm(1.25); pf.line_spacing = 1.5
    pf.space_before = Pt(0); pf.space_after = Pt(0)
    pf.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY
    for name in ('Heading 1', 'Heading 2', 'Heading 3'):
        hs = d.styles[name]
        hs.font.name = TNR; hs.font.size = Pt(14); hs.font.bold = True; hs.font.italic = False
        hs.font.color.rgb = RGBColor(0, 0, 0); hs.font.all_caps = False
        rpr = hs.element.get_or_add_rPr()
        rf = rpr.find(qn('w:rFonts'))
        if rf is None:
            rf = OxmlElement('w:rFonts'); rpr.insert(0, rf)
        for a in list(rf.attrib):
            del rf.attrib[a]
        for a in ('w:ascii', 'w:hAnsi', 'w:eastAsia', 'w:cs'):
            rf.set(qn(a), TNR)
        hpf = hs.paragraph_format
        hpf.first_line_indent = Cm(1.25); hpf.left_indent = Cm(0); hpf.line_spacing = 1.5
        hpf.space_before = Pt(0); hpf.space_after = Pt(0); hpf.keep_with_next = True
        hpf.alignment = WD_ALIGN_PARAGRAPH.LEFT
    for name, ind in (('toc 1', 0), ('toc 2', 0.5)):
        ts = d.styles[name]
        ts.font.name = TNR; ts.font.size = Pt(14)
        tpf = ts.paragraph_format
        tpf.first_line_indent = Cm(0); tpf.left_indent = Cm(ind); tpf.line_spacing = 1.5
        tpf.space_before = Pt(0); tpf.space_after = Pt(0)
        tpf.tab_stops.add_tab_stop(Cm(16.5), WD_TAB_ALIGNMENT.RIGHT, WD_TAB_LEADER.DOTS)
    # поля и колонтитулы
    for sec in d.sections:
        sec.left_margin = Cm(3); sec.right_margin = Cm(1.5)
        sec.top_margin = Cm(2); sec.bottom_margin = Cm(2)
        sec.different_first_page_header_footer = True
        for p in sec.footer.paragraphs:          # номер страницы: по центру, Times New Roman 14
            p.alignment = WD_ALIGN_PARAGRAPH.CENTER
            for r in p.runs:
                set_run_font(r, 14)
            for r in p._p.iter(qn('w:r')):
                rpr = r.find(qn('w:rPr'))
                if rpr is not None:
                    for sz in rpr.findall(qn('w:sz')):
                        sz.set(qn('w:val'), '28')
        for p in sec.first_page_footer.paragraphs:
            for r in p.runs:
                set_run_font(r, 14)
    # Word обновит оглавление и число страниц при открытии документа
    settings = d.settings.element
    for old in settings.findall(qn('w:updateFields')):
        settings.remove(old)
    upd = OxmlElement('w:updateFields'); upd.set(qn('w:val'), 'true'); settings.append(upd)
    return d


# ----------------------------------------------------------------------------------------------
TABLE_NAMES = {
    'bank': 'Банки', 'street': 'Улицы', 'unit': 'Единицы измерения', 'request_status': 'Статусы заявок',
    'legal_form': 'Организационно-правовые формы', 'profession': 'Профессии', 'specialty': 'Специальности',
    'qualification': 'Квалификации', 'personnel_event_type': 'Виды кадровых мероприятий', 'document_type': 'Виды документов',
    'restaurant': 'Рестораны', 'department': 'Подразделения ресторанов', 'warehouse': 'Склады', 'product_group': 'Группы продукции',
    'menu_product': 'Блюда (продукция) меню', 'assortment': 'Ассортимент ресторанов', 'food_product': 'Продукты питания',
    'supplier': 'Поставщики', 'delivery': 'Поставки', 'delivery_item': 'Состав поставки', 'request': 'Заявки ресторанов',
    'request_item': 'Состав заявки', 'revenue_report': 'Отчёты о выручке', 'revenue_item': 'Строки отчёта о выручке',
    'position': 'Должности', 'employee': 'Работники', 'personnel_event': 'Кадровые мероприятия',
    'stock_movement_log': 'Журнал движения продуктов', 'employee_archive': 'Архив уволенных работников',
    'app_menu': 'Структура меню приложения', 'app_user': 'Пользователи', 'app_user_right': 'Права пользователей',
    'app_user_setting': 'Настройки пользователей',
}
TABLE_KIND = {t: 'справочник' for t in ('bank', 'street', 'unit', 'request_status', 'legal_form', 'profession',
                                        'specialty', 'qualification', 'personnel_event_type', 'document_type',
                                        'product_group', 'position')}
TABLE_KIND.update({t: 'основная' for t in ('restaurant', 'department', 'warehouse', 'menu_product', 'food_product',
                                           'supplier', 'delivery', 'request', 'revenue_report', 'employee', 'personnel_event')})
TABLE_KIND.update({t: 'ассоциативная' for t in ('assortment', 'delivery_item', 'request_item', 'revenue_item')})
TABLE_KIND.update({t: 'журнал (триггеры)' for t in ('stock_movement_log', 'employee_archive')})
TABLE_KIND.update({t: 'служебная' for t in ('app_menu', 'app_user', 'app_user_right', 'app_user_setting')})

COLDESC = {
    'bank_id': 'идентификатор банка', 'bank_name': 'наименование банка', 'bik': 'БИК (9 цифр)',
    'correspondent_account': 'корреспондентский счёт (20 цифр)', 'street_id': 'идентификатор улицы', 'city': 'город',
    'street_name': 'название улицы', 'unit_id': 'идентификатор единицы измерения', 'unit_name': 'наименование единицы',
    'symbol': 'условное обозначение', 'status_id': 'идентификатор статуса заявки', 'status_name': 'наименование статуса',
    'legal_form_id': 'идентификатор ОПФ', 'ok_028_2012_code': 'код по ОК 028-2012 (ОКОПФ)', 'abbreviation': 'сокращённое наименование ОПФ',
    'profession_id': 'идентификатор профессии', 'profession_name': 'наименование профессии',
    'specialty_id': 'идентификатор специальности', 'specialty_name': 'наименование специальности',
    'qualification_id': 'идентификатор квалификации', 'qualification_name': 'наименование квалификации',
    'event_type_id': 'идентификатор вида мероприятия', 'event_type_name': 'вид кадрового мероприятия',
    'document_type_id': 'идентификатор вида документа', 'document_type_name': 'вид документа-основания',
    'restaurant_id': 'идентификатор ресторана', 'restaurant_name': 'название ресторана', 'house_room': 'дом, помещение',
    'settlement_account': 'расчётный счёт (20 цифр)', 'inn': 'ИНН (10 или 12 цифр)', 'director_name': 'ФИО директора',
    'director_phone': 'телефон директора (+7XXXXXXXXXX)', 'department_id': 'идентификатор подразделения',
    'department_name': 'название (тип) подразделения', 'purpose': 'назначение подразделения',
    'warehouse_id': 'идентификатор склада', 'group_id': 'идентификатор группы продукции', 'group_name': 'название группы',
    'menu_product_id': 'идентификатор блюда (продукции)', 'product_name': 'наименование', 'assortment_id': 'идентификатор позиции ассортимента',
    'price': 'цена, руб.', 'food_product_id': 'идентификатор продукта питания', 'stock_balance': 'остаток на складе',
    'supplier_id': 'идентификатор поставщика', 'supplier_name': 'название поставщика', 'manager_name': 'ФИО руководителя',
    'manager_phone': 'телефон руководителя', 'sales_phone': 'телефон отдела сбыта', 'delivery_id': 'идентификатор поставки',
    'planned_date': 'плановая дата поставки', 'actual_date': 'фактическая дата поставки',
    'delivery_item_id': 'идентификатор позиции поставки', 'purchase_price': 'закупочная цена, руб.', 'quantity': 'количество',
    'request_id': 'идентификатор заявки', 'request_date': 'дата заявки', 'request_item_id': 'идентификатор позиции заявки',
    'report_id': 'идентификатор отчёта', 'report_date': 'дата отчёта', 'revenue_item_id': 'идентификатор строки отчёта',
    'sales_volume': 'объём реализации', 'revenue': 'размер выручки, руб.', 'position_id': 'идентификатор должности',
    'position_name': 'наименование должности', 'okpdtr_2025_code': 'код по ОКПДТР', 'employee_id': 'идентификатор работника',
    'full_name': 'ФИО', 'sex': 'пол (М/Ж)', 'birth_date': 'дата рождения', 'house_apartment': 'дом, квартира',
    'years_of_service': 'трудовой стаж, лет', 'event_id': 'идентификатор мероприятия', 'event_date': 'дата мероприятия',
    'document_date': 'дата документа', 'document_number': 'номер документа', 'termination_reason': 'причина прекращения договора',
    'new_position_id': 'новая должность (при переводе)', 'new_department_id': 'новое подразделение (при переводе)',
    'log_id': 'идентификатор записи журнала', 'delta': 'изменение остатка', 'stock_after': 'остаток после операции',
    'reason': 'основание операции', 'logged_at': 'дата и время записи', 'termination_date': 'дата увольнения',
    'events_count': 'число кадровых мероприятий', 'archived_at': 'дата и время архивирования',
    'menu_id': 'идентификатор пункта меню', 'parent_id': 'родительский пункт (0 — первый уровень)', 'item_name': 'имя пункта меню',
    'dll_name': 'имя модуля DLL', 'function_name': 'имя функции (класса) в DLL', 'sort_order': 'порядок отображения',
    'user_id': 'идентификатор пользователя', 'login': 'имя пользователя (логин)', 'password_hash': 'хеш пароля PBKDF2-SHA256 с солью',
    'position': 'должность', 'is_admin': 'признак администратора', 'password_changed_at': 'дата смены пароля',
    'r': 'право чтения (R)', 'w': 'право записи (W)', 'e': 'право редактирования (E)', 'd': 'право удаления (D)',
    'setting_key': 'имя настройки', 'setting_value': 'значение настройки',
}


def column_constraints(sql):
    """Ограничения столбцов из текста CREATE TABLE: строка столбца -> краткая запись."""
    res = {}
    body = sql[sql.index('(') + 1: sql.rindex(')')]
    for line in body.split('\n'):
        line = re.sub(r'--.*', '', line).strip().rstrip(',')
        m = re.match(r'(\w+)\s+(INTEGER|TEXT|NUMERIC|REAL)\b(.*)', line)
        if not m:
            continue
        name, typ, rest = m.groups()
        rest = re.sub(r'\s+ON UPDATE \w+ ON DELETE (\w+)', lambda x: ' (DELETE ' + x.group(1) + ')', rest)
        rest = re.sub(r'REFERENCES (\w+)\((\w+)\)', r'FK → \1', rest)
        rest = rest.replace('PRIMARY KEY', 'PK').strip()
        res[name] = (typ, re.sub(r'\s+', ' ', rest) or '—')
    return res


DOMAIN_TABLES = ['bank', 'street', 'unit', 'request_status', 'legal_form', 'profession', 'specialty', 'qualification',
                 'personnel_event_type', 'document_type', 'product_group', 'position',
                 'restaurant', 'department', 'warehouse', 'menu_product', 'assortment', 'food_product', 'supplier',
                 'delivery', 'delivery_item', 'request', 'request_item', 'revenue_report', 'revenue_item',
                 'employee', 'personnel_event', 'stock_movement_log', 'employee_archive',
                 'app_menu', 'app_user', 'app_user_right', 'app_user_setting']


# ==============================================================================================
def build(prev=None):
    global S, doc
    S = State(prev)
    doc = setup_document()

    # ------------------------------------------------------------------ РЕФЕРАТ
    p = doc.add_paragraph(style='Normal')
    set_run_font(p.add_run('РЕФЕРАТ'), 14, bold=True)
    fmt(p, 'center', indent=False, keep=True, page_break=True)
    p_info = doc.add_paragraph(style='Normal')
    fmt(p_info, 'justify')
    para('БАЗА ДАННЫХ, СЕТЬ РЕСТОРАНОВ, РЕЛЯЦИОННАЯ МОДЕЛЬ, ER-ДИАГРАММА, НОРМАЛИЗАЦИЯ, SQLITE, SQL, ТРИГГЕР, '
         'ИНФОРМАЦИОННАЯ СИСТЕМА, C#, AVALONIA UI, РАЗГРАНИЧЕНИЕ ПРАВ ДОСТУПА, ХЕШИРОВАНИЕ ПАРОЛЕЙ')
    para('Объект исследования — деятельность сети ресторанов: закупка продуктов питания у поставщиков, хранение '
         'продуктов на центральном складе, распределение продуктов по ресторанам, учёт выручки и кадровый учёт.')
    para('Предмет исследования — информационная модель сети ресторанов и автоматизация хранения и обработки её данных '
         'средствами реляционной базы данных и настольного приложения.')
    para('Цель работы — разработка базы данных и информационной системы для сети ресторанов, позволяющей '
         'администрации сети отслеживать выручку каждого ресторана и контролировать наличие продуктов на складах.')
    para('Методы исследования: анализ предметной области, ER-моделирование и нормализация, язык SQL, '
         'объектно-ориентированное программирование, функциональное тестирование.')
    para('Результаты: спроектирована и реализована в СУБД SQLite база данных (27 таблиц предметной области, '
         '2 журнала и 4 служебные таблицы) с ограничениями целостности и триггерами; на языке C# с фреймворком '
         'Avalonia UI разработано многомодульное приложение с аутентификацией, меню по правам пользователя, '
         'справочниками, документами и справочной системой; выполнено тестирование, составлено руководство пользователя.')

    # ------------------------------------------------------------------ СОДЕРЖАНИЕ
    p = doc.add_paragraph(style='Normal')
    set_run_font(p.add_run('СОДЕРЖАНИЕ'), 14, bold=True)
    fmt(p, 'center', indent=False, page_break=True)
    toc_p = doc.add_paragraph(style='Normal')
    fmt(toc_p, 'left', indent=False)
    r = toc_p.add_run(); b = OxmlElement('w:fldChar'); b.set(qn('w:fldCharType'), 'begin'); r._r.append(b)
    r = toc_p.add_run(); it = OxmlElement('w:instrText'); it.set(qn('xml:space'), 'preserve'); it.text = ' TOC \\o "1-2" \\h \\z \\u '; r._r.append(it)
    r = toc_p.add_run(); s = OxmlElement('w:fldChar'); s.set(qn('w:fldCharType'), 'separate'); r._r.append(s)
    toc_p.add_run('TOC_PLACEHOLDER')
    r = toc_p.add_run(); e = OxmlElement('w:fldChar'); e.set(qn('w:fldCharType'), 'end'); r._r.append(e)

    # ------------------------------------------------------------------ ВВЕДЕНИЕ
    struct('Введение')
    para('Сеть ресторанов — предприятие, в котором одновременно работают несколько ресторанов, центральный склад, '
         'поставщики продуктов питания и кадровая служба. Задача администрации сети — постоянно отслеживать размер '
         'выручки по каждому ресторану и контролировать наличие продуктов на центральном складе и в ресторанах. '
         'Без информационной системы эти сведения разрознены по журналам и электронным таблицам, а выходные документы '
         '(накладные, заявки, отчёты о выручке, карточки работников) составляются вручную. Это приводит к ошибкам, '
         'дублированию данных и задержкам при принятии решений о закупках. Поэтому разработка базы данных и '
         'информационной системы для сети ресторанов является актуальной задачей, имеющей экономическую '
         'целесообразность: сокращается время на учёт и уменьшаются потери из-за отсутствия продуктов или их избытка.')
    para('Объект исследования — деятельность сети ресторанов: закупка и хранение продуктов, работа ресторанов, '
         'учёт выручки и кадровый учёт.')
    para('Предмет исследования — информационная модель сети ресторанов, структура базы данных и процедуры '
         'обработки данных, автоматизирующие указанные процессы.')
    para('Цель работы — разработка базы данных и информационной системы «Сеть ресторанов», обеспечивающих '
         'целостное хранение данных, разграничение доступа пользователей и формирование выходных документов.')
    para('Для достижения цели необходимо решить следующие задачи:')
    items([
        'проанализировать предметную область, определить входные и выходные данные и роли пользователей',
        'построить концептуальную модель базы данных (ER-диаграмму) и физическую модель',
        'обосновать выбор СУБД, языка программирования и среды разработки',
        'реализовать базу данных с ограничениями целостности, представлениями и триггерами',
        'разработать приложение с аутентификацией, меню по правам пользователя, формами работы с таблицами, '
        'документами, справочной системой и настройками',
        'протестировать приложение и подготовить руководство пользователя',
    ], numbered=True)
    para('Методы исследования: анализ предметной области и литературных источников, сравнительный анализ '
         'инструментальных средств, проектирование базы данных методом «сущность — связь» с последующей '
         'нормализацией [@date,@kuzn], объектно-ориентированное программирование, функциональное тестирование.')
    para('Используемые инструменты: СУБД SQLite 3 и утилита sqlite3, язык C# и платформа .NET 10, фреймворк '
         'Avalonia UI 11.3, ADO.NET-провайдер Microsoft.Data.Sqlite, среды разработки JetBrains Rider и '
         'Visual Studio Code, Python 3 (подготовка рисунков). Работа выполнена в соответствии с методическими '
         'указаниями [@mu_kr,@mu_app], отчёт оформлен по ГОСТ 7.32-2017 [@gost732].')

    # ------------------------------------------------------------------ 1
    h1('1 Анализ предметной области')
    para('Анализ предметной области выполнен по заданию на курсовую работу (тема № 22 «Сеть ресторанов» из '
         'перечня тем методических указаний [@mu_kr]) и дополнительно собранным сведениям о работе ресторанов. '
         'Результатами анализа являются описание процессов и данных, перечень входных и выходных документов и '
         'список пользователей с правами доступа.')
    h2('1.1 Описание предметной области (задание на выполнение работы)')
    para('Текст задания на выполнение работы.')
    para('«Разработать базу данных для сети ресторанов. Задача администрации сети заключается в том, чтобы постоянно '
         'отслеживать размер выручки (по каждому ресторану), а также контролировать наличие товаров (на центральном '
         'складе и в ресторанах). Анализ этой предметной области выявил следующие обстоятельства, которые должны быть '
         'учтены при проектировании БД.')
    items([
        'Каждый из ресторанов сети характеризуется следующими данными: название; адрес и телефон; ФИО директора; '
        'ассортимент предлагаемой продукции (по группам — закуски, первые блюда, вторые блюда, десерт, напитки, '
        'выпечка и т. д.). В ассортименте для каждой позиции указывается название блюда (продукции), группа и цена.',
        'Запасы продуктов питания, которые используются для приготовления пищи и хранятся на центральном складе, '
        'должны описываться следующими реквизитами: название продукта; единица измерения; цена; остаток на складе; поставщик.',
        'По каждому поставщику продуктов питания необходимо иметь в БД следующие сведения: название и адрес; ФИО '
        'руководителя и его телефон; банк поставщика и расчетный счет в этом банке; ИНН поставщика.',
        'При регистрации поступления продуктов питания на центральный склад в БД требуется заносить следующую '
        'информацию по каждой поставке: поставщик; дата поставки; перечень полученных продуктов (с указанием названия, '
        'закупочной цены, единицы измерения и количества для каждой позиции).',
        'Распределение продуктов по ресторанам сети осуществляется с помощью заявок. Для каждой заявки в БД фиксируется: '
        'название ресторана; дата заявки; перечень заказанных продуктов (с указанием названия, единицы измерения и '
        'количества для каждой позиции).',
        'Для учета сведений о полученной выручке в БД постоянно фиксируется: дата; ресторан; перечень реализованной '
        'продукции с указанием названия группы, объема реализации (количество порций или другая единица измерения) и '
        'размера выручки по группе»',
    ], numbered=True, sentences=True)
    para('По результатам дополнительного анализа задание расширено. Структура ресторана включает подразделения: '
         'кухню, зал обслуживания и бар, а также администрацию, закупки, логистику и технические службы. Для ресторана '
         'хранятся банковские реквизиты (банк, расчётный счёт, ИНН). Для поставщика указываются организационно-правовая '
         'форма по ОК 028-2012, телефон отдела сбыта, плановая и фактическая даты поставки. Кроме центрального склада '
         'у ресторана может быть собственный склад. Добавлен кадровый учёт: сведения о работниках (ФИО, пол, дата '
         'рождения, адрес, стаж, должность, профессия, специальность, квалификация, подразделение) и кадровые '
         'мероприятия (приём, перевод, увольнение) с документами-основаниями; сведения об уволенных работниках '
         'хранятся 5 лет.')
    para('В предметной области выделены следующие процессы (процедуры):')
    items([
        'ведение нормативно-справочной информации — банков, улиц, единиц измерения, групп продукции, '
        'организационно-правовых форм, должностей и других справочников',
        'ведение сведений о ресторанах, их подразделениях и ассортименте с ценами',
        'приём поставок на склад: регистрация поставки и её состава, увеличение остатков продуктов',
        'распределение продуктов: оформление заявок ресторанов, проверка наличия продуктов, изменение статуса заявки',
        'учёт выручки: ежедневный отчёт ресторана с объёмом реализации и выручкой по группам продукции',
        'контроль наличия продуктов: формирование ведомости остатков и списка продуктов, которые нужно заказать',
        'кадровый учёт: приём, перевод и увольнение работников, архивирование сведений об уволенных',
    ])

    h2('1.2 Перечень входных и выходных данных')
    para('Входные данные — сведения, которые пользователи вводят в систему через формы приложения. Они делятся на '
         'нормативно-справочную информацию, которая меняется редко, и оперативные данные, которые вводятся ежедневно '
         f'(таблица {next_tab()}).')
    table('Входные данные информационной системы', ['Группа', 'Данные', 'Таблицы базы данных'], [
        ['Справочники', 'банки, улицы, единицы измерения, группы продукции, статусы заявок, организационно-правовые '
         'формы, должности, профессии, специальности, квалификации, виды кадровых мероприятий, виды документов',
         'bank, street, unit, product_group, request_status, legal_form, position, profession, specialty, '
         'qualification, personnel_event_type, document_type'],
        ['Рестораны', 'рестораны и их реквизиты, подразделения, блюда, ассортимент и цены, ежедневные отчёты о выручке',
         'restaurant, department, menu_product, assortment, revenue_report, revenue_item'],
        ['Склад и закупки', 'склады, продукты питания и остатки, поставщики, поставки и их состав, заявки ресторанов и их состав',
         'warehouse, food_product, supplier, delivery, delivery_item, request, request_item'],
        ['Кадры', 'работники, кадровые мероприятия с документами-основаниями', 'employee, personnel_event'],
        ['Служебные', 'пользователи, пароли, права на пункты меню, настройки интерфейса',
         'app_user, app_user_right, app_user_setting, app_menu'],
    ], widths=[3.2, 7.3, 6.0])
    para('Выходные данные — документы, которые формируются запросами к базе данных, отображаются в таблице и '
         f'выгружаются в файл (таблица {next_tab()}). Структура каждого документа включает «шапку» с реквизитами, '
         'табличную часть и итоговую строку.')
    table('Выходные документы', ['Документ', 'Структура (реквизиты и столбцы)', 'Параметры'], [
        ['Накладная на поставку продуктов', 'номер, поставщик и его ИНН, адрес, банковские реквизиты, плановая и '
         'фактическая даты; № п/п, продукт, единица измерения, количество, цена, сумма; итоговая сумма', 'поставка'],
        ['Заявка ресторана на продукты', 'номер, ресторан, адрес, дата, статус; продукт, единица измерения, '
         'заказанное количество, остаток на складе, стоимость, отметка о наличии', 'заявка'],
        ['Выручка ресторанов за период', 'период, число ресторанов; ресторан, число отчётов, объём продаж, выручка, '
         'доля в выручке сети; итог', 'начало и конец периода'],
        ['Остатки продуктов на складах', 'склад, продукт, единица измерения, остаток, цена, стоимость остатка, '
         'отметка «заказать»; итоговая стоимость', 'верхняя граница остатка'],
        ['Личная карточка работника', 'ФИО, пол, дата рождения, адрес, стаж, должность, профессия, подразделение; '
         'история кадровых мероприятий', 'работник'],
        ['Произвольный запрос', 'результат запроса SELECT, введённого пользователем', 'текст запроса'],
    ], widths=[4.2, 9.0, 3.3])
    para('Документы выгружаются в файл CSV (открывается в MS Excel) или HTML (открывается в MS Word и браузере). '
         'Выходными данными также являются табличные формы просмотра с сортировкой и поиском.')

    h2('1.3 Список пользователей (ролей). Разграничение прав доступа пользователей')
    para('Пользователями системы являются владелец (администрация) сети, заведующий кухней ресторана, менеджер по '
         'закупкам и бухгалтер. В соответствии с методическими указаниями [@mu_app] права задаются каждому '
         'пользователю на каждый пункт меню: R — чтение, W — запись (добавление), E — редактирование, D — удаление. '
         f'Учётные записи пользователей приведены в таблице {next_tab()}.')
    table('Пользователи (роли) системы', ['Логин', 'Пользователь, должность', 'Функции в системе'], [
        ['admin', 'Ермаков Н. В., владелец сети (администратор)', 'все функции системы, управление пользователями и правами'],
        ['kitchen', 'Орлова М. И., заведующий кухней', 'просмотр продуктов и остатков, заявки на продукты, ассортимент и блюда'],
        ['buyer', 'Смирнов И. А., менеджер по закупкам', 'поставщики, поставки, продукты, обработка заявок, накладные'],
        ['accountant', 'Кузнецова О. П., бухгалтер ресторана', 'кадровый учёт, кадровые справочники, отчёты о выручке'],
    ], widths=[2.4, 6.3, 7.8])
    users = [r[0] for r in con.execute("SELECT login FROM app_user WHERE is_admin = 0 ORDER BY user_id")]
    rows = []
    for mid, parent, name in con.execute("""SELECT m.menu_id, p.item_name, m.item_name FROM app_menu m
                                            JOIN app_menu p ON p.menu_id = m.parent_id
                                            WHERE m.dll_name <> 'APP' ORDER BY p.sort_order, m.sort_order"""):
        row = [f'{parent} → {name}', 'RWED']
        for u in users:
            rr = con.execute("""SELECT r, w, e, d FROM app_user_right ur JOIN app_user u ON u.user_id = ur.user_id
                               WHERE u.login = ? AND ur.menu_id = ?""", (u, mid)).fetchone()
            row.append(''.join(c if v else '' for c, v in zip('RWED', rr)) if rr and any(rr) else '—')
        rows.append(row)
    para(f'Права пользователей на пункты меню хранятся в таблице app_user_right и приведены в таблице {next_tab()}. '
         'Администратор имеет все права (признак is_admin), его права не проверяются.')
    table('Права пользователей на пункты меню', ['Пункт меню', 'admin', *users], rows,
          widths=[9.3, 1.6, 1.8, 1.8, 2.0], size=10)
    para('Пункт меню, на который у пользователя нет права R, в меню не показывается. В формах кнопки «Добавить», '
         '«Изменить» и «Удалить» доступны только при наличии прав W, E и D соответственно; без права E форма записи '
         'открывается только для просмотра. Права изменяет администратор в окне «Разное → Пользователи и права».')

    # ------------------------------------------------------------------ 2
    h1('2 Проектирование базы данных')
    para('Проектирование выполнено в три этапа [@kiril,@date]: концептуальное (инфологическое) проектирование — '
         'выделение сущностей, атрибутов и связей; логическое (даталогическое) — преобразование модели в реляционную '
         'схему и нормализация; физическое — реализация схемы средствами СУБД SQLite с выбором типов данных и ограничений.')
    h2('2.1 Концептуальная модель (ER-диаграмма)')
    para('Концептуальная модель предметной области показана на ER-диаграмме (рисунок '
         f'{next_fig()}). Терминология концептуальной схемы соответствует ГОСТ 34.320-96 [@gost34320]: сущность — '
         'класс объектов предметной области, атрибут — свойство сущности, связь — отношение между сущностями.')
    figure('er_conceptual', 'ER-диаграмма предметной области «Сеть ресторанов»', 16.5)
    para('Основные сущности модели:')
    items([
        '**Ресторан** — название, адрес, банковские реквизиты, ИНН, ФИО и телефон директора',
        '**Подразделение** — ресторан, название (тип) и назначение подразделения',
        '**Склад** — центральный склад сети или склад ресторана',
        '**Продукт питания** — название, единица измерения, цена, остаток, склад',
        '**Поставщик** и **Поставка** — реквизиты поставщика, плановая и фактическая даты поставки',
        '**Заявка** — ресторан, дата и статус заявки',
        '**Отчёт о выручке** — дата и ресторан',
        '**Продукция** и **Группа продукции** — блюда меню, сгруппированные по видам',
        '**Сотрудник**, **Должность** и **Кадровое мероприятие** — кадровый учёт',
    ])
    para('Связи «многие ко многим» разрешены ассоциативными сущностями: «Состав поставки» (поставка — продукт, '
         'атрибуты закупочная цена и количество), «Позиция заявки» (заявка — продукт, количество), «Ассортимент» '
         '(ресторан — продукция, цена в ресторане) и «Позиция выручки» (отчёт — группа продукции, объём реализации '
         'и выручка). Все остальные связи имеют тип «один ко многим». Связь «склад — ресторан» необязательна: '
         'центральный склад не принадлежит ни одному ресторану.')
    para('При переходе к реляционной модели повторяющиеся и составные атрибуты вынесены в справочники: адрес '
         'представлен ссылкой на справочник улиц и номером дома, банк — ссылкой на справочник банков, '
         'организационно-правовая форма — ссылкой на справочник ОПФ. Таким образом, все таблицы находятся в третьей '
         'нормальной форме: значения атрибутов атомарны, неключевые атрибуты полностью зависят от первичного ключа '
         'и не зависят транзитивно друг от друга [@date,@kuzn].')
    para(f'Для работы приложения модель дополнена служебными сущностями (рисунок {next_fig()}): «Пункт меню» с '
         'рекурсивной связью «родитель — подпункт», «Пользователь», «Право пользователя на пункт меню» (ассоциативная '
         'сущность с атрибутами R, W, E, D) и «Настройка пользователя».')
    figure('service_tables', 'Служебные таблицы приложения: меню, пользователи, права и настройки', 16.5)

    h2('2.2 Описание структуры таблиц (физическая модель)')
    para(f'Физическая модель базы данных показана на рисунке {next_fig()}. Модель построена в стиле IDEF1X '
         '[@idef1x]: для каждой таблицы указаны атрибуты с типами данных, первичные (PK) и внешние (FK) ключи; '
         'сплошные линии обозначают идентифицирующие и обязательные связи, штриховые — необязательные (внешний ключ '
         'допускает NULL).')
    figure('physical', 'Физическая модель базы данных «Сеть ресторанов»', 16.5)
    para('Типы данных SQLite выбраны так: INTEGER PRIMARY KEY — суррогатные ключи (псевдоним rowid, значение '
         'присваивается автоматически); TEXT — названия, реквизиты и даты в формате ГГГГ-ММ-ДД; NUMERIC — цены, '
         'количества, выручка. Целостность обеспечивается ограничениями:')
    items([
        'NOT NULL — обязательные атрибуты',
        'UNIQUE — уникальные значения (БИК банка, пара «ресторан — блюдо» в ассортименте, пара «отчёт — группа» в выручке)',
        'CHECK — формат и допустимые значения (длина ИНН, БИК и счетов, телефон +7XXXXXXXXXX, положительные цены '
        'и количества, фактическая дата поставки не раньше плановой)',
        'FOREIGN KEY с режимами ON UPDATE CASCADE и ON DELETE RESTRICT — ссылочная целостность: нельзя удалить '
        'запись справочника или главной таблицы, на которую есть ссылки',
    ])
    rows = []
    for t in DOMAIN_TABLES:
        n = con.execute(f'SELECT count(*) FROM {t}').fetchone()[0]
        ncol = len(con.execute(f'PRAGMA table_info({t})').fetchall())
        rows.append([t, TABLE_NAMES[t], TABLE_KIND[t], ncol, n])
    para(f'Перечень таблиц базы данных приведён в таблице {next_tab()}: 12 справочников, 11 основных и '
         '4 ассоциативные таблицы предметной области, 2 журнала, заполняемые триггерами, и 4 служебные таблицы '
         'приложения. Подробная структура каждой таблицы (поля, типы, ограничения) приведена в приложении Б, '
         'скрипт создания базы данных — в приложении В.')
    table('Таблицы базы данных', ['Таблица', 'Назначение', 'Вид', 'Полей', 'Записей'], rows,
          widths=[4.2, 5.8, 3.6, 1.4, 1.5], size=10)
    para(f'Бизнес-правила, которые нельзя выразить ограничениями столбцов, реализованы триггерами (таблица {next_tab()}).')
    table('Триггеры базы данных', ['Триггер', 'Событие', 'Действие'], [
        ['trg_delivery_item_ai', 'после добавления позиции поставки', 'увеличивает остаток продукта на количество '
         'поставки и записывает операцию в журнал движения продуктов'],
        ['trg_delivery_item_bd', 'перед удалением позиции поставки', 'запрещает удаление, если остаток продукта '
         'меньше количества в поставке'],
        ['trg_request_item_bi', 'перед добавлением позиции заявки', 'отклоняет заявку, если на складе недостаточно продукта'],
        ['trg_employee_bd', 'перед удалением работника', 'запрещает удаление, если со дня увольнения прошло менее '
         '5 лет; иначе переносит сведения в архив уволенных'],
    ], widths=[4.4, 4.6, 7.5])

    # ------------------------------------------------------------------ 3
    h1('3 Выбор и обоснование инструментальных средств для разработки программного обеспечения')
    para('Требования к инструментальным средствам вытекают из задания и методических указаний [@mu_app]: '
         'настольное приложение с формами, таблицами и меню; многомодульная архитектура с модулями DLL и явным '
         'связыванием; работа с локальной реляционной базой данных; разработка на компьютере под управлением macOS '
         'с возможностью запуска в Windows на компьютерах кафедры.')
    h2('3.1 Выбор системы управления базами данных')
    para('Сравнение реляционных СУБД рассматривается в ряде работ. И. А. Демахин [@demakhin] приходит к выводу, что '
         'PostgreSQL подходит для многофункциональных систем со сложными запросами, MySQL — лёгкая и простая в '
         'настройке система, а SQLite — удобный вариант для встроенных приложений. П. А. Корчагин и Э. Г. Ахметшина '
         '[@korchagin] сравнили PostgreSQL, MySQL и SQLite на одном прототипе: SQLite показала наименьшее время '
         'отклика в четырёх из пяти сценариев операций создания, чтения, изменения и удаления данных и рекомендована '
         'для локальных проектов, а PostgreSQL и MySQL — при большом числе клиентов. А. М. Бахмат [@bakhmat] '
         'сравнивает Oracle, MySQL, Microsoft SQL Server и PostgreSQL по рейтингу DB-Engines и востребованности. '
         'Разработчики SQLite рекомендуют её для приложений одного рабочего места, где база данных хранится '
         f'локально [@sqlite_when]. Сравнение СУБД по критериям, важным для данной системы, приведено в таблице {next_tab()}.')
    table('Сравнение СУБД', ['Критерий', 'SQLite', 'PostgreSQL', 'MySQL'], [
        ['Архитектура', 'встраиваемая библиотека, база — один файл', 'клиент-серверная', 'клиент-серверная'],
        ['Установка и администрирование', 'не требуются', 'установка сервера, пользователи, роли', 'установка сервера, пользователи'],
        ['Одновременная работа', 'много читателей, один писатель', 'многопользовательская', 'многопользовательская'],
        ['Разграничение прав', 'средствами приложения и функции авторизации', 'GRANT и REVOKE, роли', 'GRANT и REVOKE'],
        ['Перенос базы', 'копирование файла', 'резервная копия, дамп', 'резервная копия, дамп'],
        ['Лицензия', 'общественное достояние', 'PostgreSQL License', 'GPL или коммерческая'],
    ], widths=[4.3, 4.4, 3.9, 3.9])
    para('Выбрана СУБД SQLite: система предназначена для одного рабочего места администрации сети, не требует '
         'установки сервера, файл базы данных переносится вместе с программой, поддерживаются внешние ключи, '
         'ограничения CHECK, триггеры, представления и оконные функции. Отсутствие пользователей СУБД компенсируется '
         'таблицами пользователей и прав в базе данных и функцией авторизации SQLite [@sqlite_auth], которая '
         'ограничивает действия произвольных запросов.')
    h2('3.2 Выбор языка программирования')
    para('Язык программирования выбирался вместе с фреймворком графического интерфейса. Для настольных приложений '
         'используются: для C# — Windows Forms, WPF, .NET MAUI и Avalonia UI; для C++ и Python — Qt; для JavaScript — '
         'Electron; для Python — Tkinter [@cherepanov]. Windows Forms и WPF работают только в Windows '
         '[@winforms,@wpf], .NET MAUI не поддерживает Linux и ориентирован на мобильные платформы [@maui]. Avalonia UI '
         '— открытый кроссплатформенный фреймворк с языком разметки XAML, близким к WPF, и собственной отрисовкой, '
         'поэтому интерфейс одинаково выглядит в Windows, macOS и Linux [@avalonia]. Qt — зрелый фреймворк C++ с '
         'привязками для Python [@qt], Electron объединяет Chromium и Node.js, из-за чего каждое приложение содержит '
         'браузерный движок [@electron]. В работе [@milich] отмечены большие различия этих средств в потреблении '
         f'памяти и интеграции с операционной системой. Сравнение приведено в таблице {next_tab()}.')
    table('Сравнение языков и средств разработки настольных приложений', ['Средство', 'Язык', 'Платформы', 'Достоинства', 'Недостатки'], [
        ['Windows Forms', 'C#', 'Windows', 'простота, визуальный конструктор', 'только Windows'],
        ['WPF', 'C#, XAML', 'Windows', 'привязка данных, стили, DataGrid', 'только Windows'],
        ['.NET MAUI', 'C#, XAML', 'Windows, macOS, Android, iOS', 'единый код для мобильных и настольных платформ', 'нет Linux и встроенного DataGrid'],
        ['Avalonia UI', 'C#, XAML', 'Windows, macOS, Linux', 'модель WPF, одинаковый вид на всех ОС, DataGrid', 'меньше готовых компонентов, чем у WPF'],
        ['Qt', 'C++, Python', 'Windows, macOS, Linux', 'зрелость, производительность', 'лицензирование, сложность C++'],
        ['Electron', 'JavaScript', 'Windows, macOS, Linux', 'веб-технологии', 'большой размер и расход памяти'],
        ['Tkinter', 'Python', 'Windows, macOS, Linux', 'входит в стандартную библиотеку', 'устаревший вид, нет таблиц с сортировкой'],
    ], widths=[2.9, 2.3, 3.6, 4.0, 3.7], size=11)
    para('Выбран язык C# на платформе .NET 10 с фреймворком Avalonia UI. Достоинства языка: строгая статическая '
         'типизация; сборки .NET (DLL) загружаются во время выполнения методом Assembly.LoadFrom [@loadfrom], а класс '
         'функции находится по имени механизмом отражения, что прямо реализует требование о модулях DLL с явным '
         'связыванием; в стандартной библиотеке есть криптографические функции; C# входит в число наиболее '
         'используемых языков [@so_survey], что обеспечивает обширную документацию. Доступ к базе данных выполняется '
         'через ADO.NET-провайдер Microsoft.Data.Sqlite [@mds].')
    h2('3.3 Выбор интегрированной среды разработки')
    para('Для разработки использовалась JetBrains Rider — кроссплатформенная среда для .NET с поддержкой Avalonia '
         '[@rider], а также Visual Studio Code с расширением C# Dev Kit. Сборка выполняется утилитой dotnet из состава '
         '.NET SDK 10. Visual Studio не выбрана, так как её полная версия работает только в Windows. Для проверки базы '
         'данных и отладки запросов использовалась утилита командной строки sqlite3.')

    # ------------------------------------------------------------------ 4
    h1('4 Программная реализация информационной системы')
    h2('4.1 Архитектура приложения')
    para(f'Приложение многомодульное (рисунок {next_fig()}). Головной модуль RestaurantIS (EXE) выполняет '
         'аутентификацию пользователя, строит меню по таблице app_menu с учётом прав и вызывает функции модулей. '
         'Каждый остальной модуль — отдельная сборка DLL с логически связанными функциями. Головной модуль не '
         'ссылается на модули при компиляции: они копируются в подпапку Modules и загружаются во время работы '
         'программы (явное связывание).')
    figure('arch', 'Архитектура приложения', 16.5)
    para(f'Назначение модулей приведено в таблице {next_tab()}.')
    table('Модули приложения', ['Модуль', 'Назначение', 'Функции (классы)'], [
        ['RestaurantIS (EXE)', 'вход, меню, загрузка модулей, выход', 'LoginWindow, MainWindow, ModuleLoader'],
        ['RestaurantIS.Core', 'доступ к БД, сеанс и права, хеширование паролей, универсальные формы', 'Db, Session, PasswordHasher, TableWindow, EditWindow'],
        ['REFER.dll', 'справочники', 'Banks, Streets, Units, ProductGroups и др. (12 функций)'],
        ['DATA.dll', 'основные и ассоциативные таблицы', 'Restaurants, FoodProducts, Suppliers, Deliveries, Requests, Employees и др. (14 функций)'],
        ['DOCS.dll', 'выходные документы и произвольный запрос', 'DeliveryNote, RequestDocument, RevenueSummary, StockBalance, EmployeeCard, FreeQuery'],
        ['MISC.dll', 'пункт «Разное»', 'Settings, ChangePassword, Users'],
        ['HELP.dll', 'пункт «Справка»', 'Contents, About'],
    ], widths=[3.4, 5.6, 7.5], size=11)
    para('Функция модуля — класс, реализующий интерфейс IModuleCommand с методом Execute. Контекст вызова '
         'содержит сеанс пользователя (подключение к базе, сведения о пользователе, настройки), пункт меню, права '
         'пользователя на этот пункт и главное окно. Алгоритм вызова функции пункта меню:')
    items([
        'пользователь выбирает пункт меню, из строки app_menu берутся имя DLL и имя функции',
        'повторно проверяется право R пользователя на пункт меню',
        'если сборка ещё не загружена, она загружается методом Assembly.LoadFrom из папки Modules и кешируется',
        'в сборке ищется класс с именем функции, реализующий IModuleCommand, и создаётся его экземпляр',
        'вызывается метод Execute, ошибки загрузки и выполнения перехватываются и выводятся в окне сообщения',
    ], numbered=True)

    h2('4.2 Аутентификация, авторизация и построение меню')
    para('Пароль хранится в поле app_user.password_hash в виде строки «pbkdf2-sha256$итерации$соль$хеш». Хеш '
         f'вычисляется по формуле ({next_frm()}) функцией PBKDF2 [@rfc8018] на основе HMAC-SHA256:')
    formula(mr('H') + mr('=PBKDF2', True) + mr('(') + mr('HMAC-SHA256', True) + mr(', ') + mr('P') + mr(', ') + mr('s')
            + mr(', ') + mr('c') + mr(', ') + mr('32', True) + mr(')'))
    para('где //H// — хеш длиной 32 байта; //P// — пароль; //s// — случайная соль длиной 16 байт; //c// — число '
         'итераций (100 000). Соль защищает от атак по заранее вычисленным таблицам, а большое число итераций '
         'замедляет перебор паролей.')
    para('При входе по логину находится запись пользователя, из неё берутся соль и число итераций, хеш введённого '
         'пароля вычисляется заново и сравнивается с сохранённым за постоянное время. При ошибке выводится одинаковое '
         'сообщение «Неверное имя пользователя или пароль», чтобы не раскрывать существование логина; после трёх '
         'неудачных попыток подряд вход блокируется на 30 секунд.')
    para('После входа загружаются строки app_menu и права пользователя из app_user_right. Меню строится рекурсивно '
         'от пунктов с parent_id = 0: пункт без подпунктов показывается, если у пользователя есть право R; пункт с '
         'подпунктами — если виден хотя бы один подпункт; пункт «Выход» показывается всегда. Смена пароля требует '
         'ввода текущего пароля и проверяет сложность нового (не менее 8 символов, буквы и цифры, не содержит логин).')

    h2('4.3 Процедуры доступа к данным')
    para('Все справочники и таблицы обслуживает универсальная форма TableWindow. Функции модулей REFER и DATA '
         'только описывают таблицу объектом TableSpec: имя таблицы и ключа, заголовок, столбцы (тип, обязательность, '
         'длина, шаблон, диапазон, значение по умолчанию, связь со справочником) и связанные таблицы. По описанию форма '
         'строит запрос просмотра, в котором внешние ключи заменяются названиями из справочников с помощью '
         'коррелированных подзапросов, например для таблицы «Поставки» вместо кода поставщика выводится '
         '«ООО «Сибирские продукты»». Операции над таблицей:')
    items([
        '**сортировка** — щелчок по заголовку столбца сортирует строки по возрастанию, повторный — по убыванию',
        '**поиск** — подстрока ищется без учёта регистра во всех или в выбранном столбце',
        '**добавление** — форма открывается со значениями по умолчанию (текущая дата, город «Новосибирск», статус '
        'заявки «Новая», телефон «+7»), выполняется запрос INSERT с параметрами',
        '**изменение и удаление** — запросы UPDATE и DELETE по первичному ключу, удаление после подтверждения',
        '**связанные таблицы** — состав поставки, состав заявки, строки отчёта о выручке и ассортимент открываются '
        'для выбранной записи главной таблицы, внешний ключ на неё подставляется автоматически',
    ])
    para('Проверка данных выполняется до обращения к базе: обязательность, длина и формат (БИК — 9 цифр, ИНН — 10 или '
         '12 цифр, счёт — 20 цифр, телефон — +7XXXXXXXXXX), числа и их диапазон, даты (не в будущем, возраст работника '
         '14–100 лет), зависимости между полями (фактическая дата поставки не раньше плановой). Все запросы '
         'параметризованы, что исключает SQL-инъекции.')

    h2('4.4 Алгоритмы обработки данных и формирования документов')
    para('Окно документа содержит параметры, текстовое поле с SQL-запросом, таблицу результата, «шапку» документа, '
         'итоговую строку и кнопки экспорта в CSV и HTML. Расчётные показатели документов вычисляются запросами '
         'с агрегатными функциями.')
    para(f'Сумма накладной на поставку вычисляется по формуле ({next_frm()}):')
    formula(msub(mr('C'), mr('n')) + mr('=') + msum(mr('k=1'), mr('m'), msub(mr('q'), mr('k')) + mr('·', True) + msub(mr('p'), mr('k'))))
    para('где //C//_{n} — сумма накладной по поставке //n//, руб.; //m// — число позиций поставки; //q//_{k} — количество '
         'продукта в позиции //k//; //p//_{k} — закупочная цена продукта в позиции //k//, руб.')
    para(f'Доля ресторана в выручке сети за период рассчитывается по формуле ({next_frm()}):')
    formula(msub(mr('D'), mr('i')) + mr('=') + mfrac(msub(mr('R'), mr('i')), msum(mr('j=1'), mr('N'), msub(mr('R'), mr('j'))))
            + mr('·100 %', True))
    para('где //D//_{i} — доля ресторана //i//, %; //R//_{i} — выручка ресторана //i// за период (сумма поля revenue '
         'строк его отчётов), руб.; //N// — число ресторанов сети.')
    para(f'При добавлении позиции поставки триггер trg_delivery_item_ai пересчитывает остаток продукта по формуле ({next_frm()}):')
    formula(msub(mr('Q'), mr('new')) + mr('=') + msub(mr('Q'), mr('old')) + mr('+') + mr('q'))
    para('где //Q//_{new} и //Q//_{old} — остаток продукта после и до поставки; //q// — количество продукта в позиции '
         'поставки. При добавлении позиции заявки триггер trg_request_item_bi проверяет условие //q// ≤ //Q// и при '
         f'его нарушении отклоняет операцию. Стоимость остатков в ведомости вычисляется аналогично формуле ({S.frm - 2}) '
         'как сумма произведений остатка на цену, а продукты с остатком менее 20 единиц отмечаются «заказать».')
    para('Произвольный запрос пользователя может изменить данные, поэтому выполняются меры защиты:')
    items([
        'разрешены только запросы, начинающиеся с SELECT или WITH',
        'запрос выполняется в отдельном подключении в режиме «только чтение»',
        'функция авторизации SQLite разрешает только чтение, а чтение служебных таблиц пользователей запрещено всем, '
        'кроме администратора',
    ])
    h2('4.5 Обработка исключений')
    para('Ошибки базы данных перехватываются и переводятся в понятные сообщения: нарушение внешнего ключа («запись '
         'используется в других таблицах»), уникальности, ограничения CHECK, NOT NULL; сообщения триггеров, например '
         '«Заявка отклонена: на складе недостаточно продукта», выводятся без изменений. Ошибки загрузки модулей, '
         'открытия базы данных и экспорта в файл также перехватываются, программа при этом продолжает работу. '
         'Исходные тексты основных модулей приведены в приложении Г.')

    # ------------------------------------------------------------------ 5
    h1('5 Тестирование разработанного программного обеспечения')
    para('Тестирование выполнялось на рабочей версии программы под macOS для четырёх пользователей с разными '
         'правами. Проверялись функции работы с данными, ограничения целостности базы данных и разграничение '
         'доступа. Снимки экрана подготовлены утилитой, которая открывает окна приложения в безэкранном режиме '
         'Avalonia.Headless [@headless], выполняет действия пользователя и сохраняет изображение окна; утилита работает '
         f'с копией базы данных. Результаты тестирования функций работы с данными приведены в таблице {next_tab()}.')
    F = lambda *ns: ', '.join(figref(n) for n in ns)
    table('Тестирование функций работы с данными', ['№', 'Проверка', 'Ожидаемый результат', 'Результат'], [
        [1, 'Добавление записи в справочник', 'поля заполнены значениями по умолчанию, запись сохранена', f'выполнено, рисунки {F("07_bank_add_defaults", "08b_bank_added")}'],
        [2, 'Ввод некорректных данных', 'список ошибок, запись не сохранена', f'выполнено, рисунок {F("08_bank_validation")}'],
        [3, 'Изменение и удаление записи', 'запросы UPDATE и DELETE выполнены', f'выполнено, рисунки {F("12_restaurant_edit", "09_delete_confirm")}'],
        [4, 'Удаление записи, на которую есть ссылки', 'сообщение о нарушении ссылочной целостности', f'выполнено, рисунок {F("10_delete_fk_error")}'],
        [5, 'Сортировка и поиск', 'строки упорядочены, найдены записи с подстрокой', f'выполнено, рисунки {F("11_restaurants_sorted", "14_employees_search")}'],
        [6, 'Замена внешних ключей названиями', 'названия вместо кодов', f'выполнено, рисунки {F("11_restaurants_sorted", "16_delivery_items")}'],
        [7, 'Добавление позиции заявки сверх остатка', 'сообщение триггера, запись не сохранена', f'выполнено, рисунок {F("34_request_trigger_error")}'],
        [8, 'Формирование документов и экспорт', 'документ сформирован, файл создан', f'выполнено, рисунки {F("17_doc_delivery_note", "18_doc_revenue", "19_doc_stock", "20_doc_employee_card")}'],
    ], widths=[0.9, 4.8, 5.4, 5.4], size=11)
    para('Пример проверки ограничения базы данных показан на рисунке '
         f'{next_fig()}: заведующий кухней пытается добавить в заявку 100 000 единиц продукта, триггер '
         'trg_request_item_bi отклоняет операцию, сообщение триггера выводится в форме, запись не сохраняется.')
    figure('34_request_trigger_error', 'Сообщение триггера базы данных при добавлении позиции заявки')
    para(f'Результаты тестирования защиты и разграничения доступа приведены в таблице {next_tab()}.')
    table('Тестирование защиты и разграничения доступа', ['№', 'Проверка', 'Ожидаемый результат', 'Результат'], [
        [1, 'Вход с верным логином и паролем', 'открывается главное окно с меню по правам', f'выполнено, рисунок {F("03_main_admin")}'],
        [2, 'Вход с неверным паролем', 'сообщение об ошибке, счётчик попыток', f'выполнено, рисунок {F("02_login_error")}'],
        [3, 'Меню пользователей с разными правами', 'видны только пункты с правом R', f'выполнено, рисунки {F("31_main_kitchen", "35_main_buyer")}'],
        [4, 'Ограничение операций правами W, E, D', 'кнопки недоступны', f'выполнено, рисунки {F("33_kitchen_food_readonly", "36_buyer_requests")}'],
        [5, 'Запрос, изменяющий данные', 'запрос отклонён', f'выполнено, рисунок {F("22_free_query_denied")}'],
        [6, 'Чтение таблицы app_user пользователем без прав администратора', 'запрос отклонён', f'выполнено, рисунок {F("37_buyer_query_denied")}'],
        [7, 'Смена пароля', 'проверка требований, хеш обновлён', f'выполнено, рисунки {F("26_change_password_error", "28_change_password_ok")}'],
        [8, 'Изменение прав пользователя', 'права сохранены в app_user_right', f'выполнено, рисунки {F("29_users", "30_rights_kitchen")}'],
        [9, 'Выход из профиля', 'переход к окну аутентификации', f'выполнено, рисунок {F("39_logout_login")}'],
    ], widths=[0.9, 5.2, 5.0, 5.4], size=11)
    para(f'На рисунке {next_fig()} показана попытка выполнить в окне произвольного запроса команду DELETE: запрос '
         'отклонён, данные не изменены.')
    figure('22_free_query_denied', 'Попытка выполнить запрос DELETE в окне произвольного запроса')
    para('Все проверки пройдены, ошибок в работе приложения не обнаружено. Руководство пользователя, составленное '
         'с учётом ГОСТ Р ИСО/МЭК 15910-2002 [@gost15910], приведено в приложении А.')

    # ------------------------------------------------------------------ ЗАКЛЮЧЕНИЕ
    struct('Заключение')
    para('В ходе курсовой работы разработаны база данных и информационная система «Сеть ресторанов», позволяющие '
         'администрации сети отслеживать выручку каждого ресторана и контролировать наличие продуктов на складах. '
         'Цель работы достигнута, все поставленные задачи решены.')
    items([
        'Проведён анализ предметной области: описаны процессы, входные данные и шесть выходных документов, '
        'определены четыре пользователя и их права на каждый пункт меню.',
        'Построены концептуальная модель (ER-диаграмма) и физическая модель базы данных в третьей нормальной форме: '
        '27 таблиц предметной области, 2 журнала и 4 служебные таблицы с ограничениями NOT NULL, UNIQUE, CHECK, внешними '
        'ключами и четырьмя триггерами.',
        'Обоснован выбор СУБД SQLite, языка C# с фреймворком Avalonia UI и среды разработки JetBrains Rider.',
        'Разработано многомодульное приложение: головной модуль и пять модулей DLL с явным связыванием; '
        'аутентификация с хешированием паролей PBKDF2-SHA256; меню, построенное по правам пользователя; '
        '12 справочников и 14 основных и ассоциативных таблиц с сортировкой, поиском, проверкой данных и '
        'значениями по умолчанию; пять документов и произвольный запрос с экспортом в CSV и HTML; справочная '
        'система, настройки интерфейса и смена пароля.',
        'Проведено функциональное тестирование, все проверки пройдены, подготовлено руководство пользователя.',
    ], numbered=True, sentences=True)
    para('Направления развития системы: переход на клиент-серверную СУБД PostgreSQL при работе нескольких '
         'ресторанов одновременно, учёт списания продуктов по технологическим картам блюд и прогнозирование '
         'потребности в продуктах по истории выручки.')

    # ------------------------------------------------------------------ ИСТОЧНИКИ
    struct('Список использованных источников')
    p_src_anchor = doc.add_paragraph(style='Normal')  # заполняется после приложений
    fmt(p_src_anchor)

    # ------------------------------------------------------------------ ПРИЛОЖЕНИЕ А
    appendix('А', 'Руководство пользователя')
    h2('Назначение и условия применения')
    para('Программа «Сеть ресторанов» предназначена для ведения базы данных сети ресторанов: справочников, '
         'ресторанов, складов, поставок, заявок, выручки и кадров, а также для формирования выходных документов. '
         'Для работы нужна среда выполнения .NET 10 (Windows, macOS или Linux). Программа запускается файлом '
         'RestaurantIS (RestaurantIS.exe в Windows); рядом должна находиться папка Modules с модулями REFER.dll, '
         'DATA.dll, DOCS.dll, MISC.dll и HELP.dll. База данных restaurant_is.sqlite ищется в папке db рядом с программой. '
         f'Учётные записи, создаваемые при первом запуске, приведены в таблице {next_tab()}; пароли рекомендуется '
         'сменить после первого входа.')
    table('Учётные записи по умолчанию', ['Логин', 'Пароль', 'Пользователь'], [
        ['admin', 'Admin2026', 'владелец сети (администратор)'], ['kitchen', 'Kitchen2026', 'заведующий кухней'],
        ['buyer', 'Buyer2026', 'менеджер по закупкам'], ['accountant', 'Account2026', 'бухгалтер ресторана']],
        widths=[3.5, 4.0, 9.0])
    h2('Вход в систему')
    para(f'При запуске открывается окно «Вход в систему» (рисунок {next_fig()}). Введите имя пользователя и пароль '
         'и нажмите «Войти» или Enter; кнопка «Отмена» (Esc) завершает работу программы.')
    figure('01_login', 'Окно аутентификации пользователя')
    para(f'При неверном логине или пароле выводится сообщение с номером попытки (рисунок {next_fig()}), поле пароля '
         'очищается. После трёх неудачных попыток кнопка «Войти» блокируется на 30 секунд.')
    figure('02_login_error', 'Сообщение о неверном имени пользователя или пароле')
    h2('Главное окно и меню')
    para(f'После входа открывается главное окно (рисунок {next_fig()}). Вверху расположено главное меню, в центре — '
         'стартовая страница с доступными пользователю функциями (справа от пункта показаны права R, W, E, D), внизу — '
         'строка состояния с именем пользователя, числом доступных функций и файлом базы данных.')
    figure('03_main_admin', 'Главное окно администратора')
    para(f'Меню открывается щелчком мыши или клавишей Alt. На рисунке {next_fig()} открыт пункт «Справочники», на '
         f'рисунке {next_fig(1)} — «Документы».')
    figure('04_menu_refs', 'Пункт меню «Справочники»')
    figure('05_menu_docs', 'Пункт меню «Документы»')
    para(f'Состав меню зависит от прав пользователя. Заведующему кухней (рисунки {next_fig()}, {next_fig(1)}) '
         'доступны 16 функций: нет поставщиков, поставок, раздела «Кадры» и пункта «Пользователи и права». '
         f'Главное окно менеджера по закупкам показано на рисунке {next_fig(2)}.')
    figure('31_main_kitchen', 'Главное окно заведующего кухней')
    figure('32_menu_kitchen', 'Меню «Склад и закупки» заведующего кухней')
    figure('35_main_buyer', 'Главное окно менеджера по закупкам')
    h2('Работа со справочниками')
    para(f'Выберите «Справочники → Банки». Откроется окно справочника (рисунок {next_fig()}) с панелью кнопок '
         '«Добавить», «Изменить», «Удалить», «Обновить», строкой поиска и таблицей записей. Клавиши: Insert — '
         'добавить, F2 или Enter — изменить, Delete — удалить, F5 — обновить, Ctrl+F — поиск, Esc — закрыть окно.')
    figure('06_banks', 'Окно справочника «Банки»')
    para(f'Кнопка «Добавить» открывает форму новой записи (рисунок {next_fig()}). Поля заполнены значениями по '
         'умолчанию, обязательные поля отмечены знаком «*».')
    figure('07_bank_add_defaults', 'Форма добавления записи со значениями по умолчанию')
    para(f'Если данные некорректны, запись не сохраняется, а под полями выводится список ошибок (рисунок {next_fig()}).')
    figure('08_bank_validation', 'Проверка корректности вводимых данных')
    para(f'После ввода правильных значений (рисунок {next_fig()}) нажмите «Сохранить». Запись добавляется в базу, '
         f'таблица обновляется, новая запись выделяется (рисунок {next_fig(1)}).')
    figure('08a_bank_add_filled', 'Форма с корректно заполненными полями')
    figure('08b_bank_added', 'Добавленная запись в справочнике «Банки»')
    para(f'Для удаления выберите запись и нажмите «Удалить». Программа запрашивает подтверждение (рисунок {next_fig()}). '
         'Запись, на которую ссылаются другие таблицы, удалить нельзя — выводится сообщение (рисунок '
         f'{next_fig(1)}). Остальные справочники работают так же.')
    figure('09_delete_confirm', 'Подтверждение удаления записи', 9)
    figure('10_delete_fk_error', 'Сообщение о невозможности удалить используемую запись', 9)
    h2('Работа с основными таблицами')
    para(f'Окно «Рестораны → Рестораны сети» показано на рисунке {next_fig()}. Вместо кодов улицы и банка выводятся '
         'их названия. Щелчок по заголовку столбца сортирует таблицу по возрастанию, повторный — по убыванию. '
         'Кнопки над таблицей открывают подразделения, ассортимент, заявки и отчёты о выручке выбранного ресторана.')
    figure('11_restaurants_sorted', 'Таблица «Рестораны сети», сортировка по названию по убыванию')
    para(f'Форма изменения записи (рисунок {next_fig()}) открывается кнопкой «Изменить», клавишей F2 или двойным '
         'щелчком. Значения внешних ключей выбираются из выпадающих списков справочников.')
    figure('12_restaurant_edit', 'Форма изменения записи с выбором значений из справочников')
    para(f'Кнопка «Подразделения» открывает подразделения выбранного ресторана (рисунок {next_fig()}).')
    figure('13_restaurant_departments', 'Подразделения выбранного ресторана')
    para('Для поиска введите текст в поле «Поиск», выберите столбец и нажмите «Найти» (Enter). На рисунке '
         f'{next_fig()} в таблице «Работники» найдены записи, содержащие слово «повар». Кнопка «Сбросить» показывает все записи.')
    figure('14_employees_search', 'Поиск в таблице «Работники»')
    para(f'В окне «Склад и закупки → Поставки» (рисунок {next_fig()}) выберите поставку и нажмите «Состав поставки» — '
         f'откроется перечень продуктов поставки (рисунок {next_fig(1)}). При добавлении позиции остаток продукта '
         'увеличивается автоматически.')
    figure('15_deliveries', 'Таблица «Поставки»')
    figure('16_delivery_items', 'Состав выбранной поставки')
    para('Права пользователя ограничивают операции. Заведующему кухней таблица «Продукты питания» доступна только '
         f'для чтения (рисунок {next_fig()}): кнопки «Добавить» и «Удалить» недоступны, вместо «Изменить» — «Просмотр». '
         'Менеджеру по закупкам в таблице «Заявки ресторанов» разрешены чтение и изменение (рисунок '
         f'{next_fig(1)}). Сообщение триггера при нарушении правил базы данных показано на рисунке {figref("34_request_trigger_error")}.')
    figure('33_kitchen_food_readonly', 'Таблица «Продукты питания» у пользователя с правом только на чтение')
    figure('36_buyer_requests', 'Таблица «Заявки ресторанов» у пользователя с правами R и E')
    h2('Документы')
    para(f'Окно документа (рисунок {next_fig()}) содержит параметры (здесь — выбор поставки), текстовое поле с '
         'запросом, кнопки «Выполнить» (F9), «Экспорт в Excel (CSV)» и «Экспорт в Word (HTML)», реквизиты документа, '
         'таблицу результата и строку с итогом. При смене параметра документ формируется заново.')
    figure('17_doc_delivery_note', 'Документ «Накладная на поставку продуктов»')
    para(f'Документ «Выручка ресторанов за период» (рисунок {next_fig()}) выводит выручку, объём продаж и долю каждого '
         'ресторана за период, заданный календарями «Период с» и «по».')
    figure('18_doc_revenue', 'Документ «Выручка ресторанов за период»')
    para(f'На рисунках {next_fig()} и {next_fig(1)} показаны документы «Остатки продуктов на складах» и «Личная '
         'карточка работника».')
    figure('19_doc_stock', 'Документ «Остатки продуктов на складах»')
    figure('20_doc_employee_card', 'Документ «Личная карточка работника»')
    para(f'Пункт «Произвольный запрос» (рисунок {next_fig()}) позволяет выполнить любой запрос на выборку и сохранить '
         f'результат в файл. Запросы, изменяющие данные, не выполняются (рисунок {figref("22_free_query_denied")}); '
         f'пользователь без прав администратора не может прочитать таблицы пользователей (рисунок {next_fig(1)}).')
    figure('21_free_query', 'Окно произвольного запроса')
    figure('37_buyer_query_denied', 'Запрет чтения таблицы app_user для пользователя buyer')
    h2('Справка')
    para(f'Пункт «Справка → Содержание» открывает справочную систему (рисунок {next_fig()}): слева оглавление, справа '
         f'текст выбранного раздела. Пункт «Справка → О программе» открывает сведения о программе (рисунок {next_fig(1)}).')
    figure('23_help_contents', 'Справочная система')
    figure('24_about', 'Окно «О программе»', 10)
    h2('Настройка, смена пароля, пользователи и права')
    para(f'Пункт «Разное → Настройка» (рисунок {next_fig()}) позволяет изменить размер шрифта, тему оформления, '
         'высоту строк таблиц и отключить подтверждение удаления. Настройки сохраняются для пользователя в базе '
         f'данных; пример тёмной темы с увеличенным шрифтом показан на рисунке {next_fig(1)}.')
    figure('25_settings', 'Окно «Настройка»', 10)
    figure('38_dark_theme', 'Тёмная тема и увеличенный шрифт')
    para(f'Пункт «Разное → Сменить пароль» (рисунок {next_fig()}): введите текущий пароль, новый пароль и его '
         'подтверждение. Если новый пароль не удовлетворяет требованиям, выводится ошибка; при успешной смене — '
         f'сообщение (рисунок {next_fig(1)}).')
    figure('26_change_password_error', 'Окно «Смена пароля» с сообщением об ошибке', 9.5)
    figure('28_change_password_ok', 'Сообщение об успешной смене пароля', 9)
    para(f'Администратору доступен пункт «Разное → Пользователи и права» (рисунок {next_fig()}): добавление, '
         'изменение и удаление пользователей, назначение пароля. Кнопка «Права доступа» открывает таблицу прав '
         f'выбранного пользователя (рисунок {next_fig(1)}), где флажками задаются права R, W, E, D на каждый пункт меню.')
    figure('29_users', 'Окно «Пользователи и права»')
    figure('30_rights_kitchen', 'Права пользователя kitchen на пункты меню')
    h2('Выход')
    para('Пункт меню «Выход» закрывает окна пользователя, завершает сеанс и открывает окно аутентификации с '
         f'подставленным логином последнего пользователя (рисунок {next_fig()}).')
    figure('39_logout_login', 'Окно аутентификации после выхода из профиля')

    # ------------------------------------------------------------------ ПРИЛОЖЕНИЕ Б
    appendix('Б', 'Структура таблиц базы данных')
    para(f'В таблицах {S.tab + 1}–{S.tab + len(DOMAIN_TABLES)} приведена структура таблиц базы данных: поле, тип данных SQLite, '
         'ограничения (PK — первичный ключ, FK — внешний ключ, DELETE RESTRICT/CASCADE — поведение при удалении '
         'родительской записи) и описание поля.')
    for t in DOMAIN_TABLES:
        sql = con.execute("SELECT sql FROM sqlite_schema WHERE name = ?", (t,)).fetchone()[0]
        cons = column_constraints(sql)
        rows = []
        for c in con.execute(f'PRAGMA table_info({t})'):
            typ, rest = cons.get(c[1], (c[2], '—'))
            if t == 'app_user_right' and c[1] in ('user_id', 'menu_id'):
                rest = 'PK (составной), ' + rest
            if t == 'app_user_setting' and c[1] in ('user_id', 'setting_key'):
                rest = ('PK (составной), ' + rest).rstrip(', —')
            rows.append([c[1], typ, rest, COLDESC.get(c[1], '')])
        table(f'Структура таблицы {t} ({TABLE_NAMES[t]})', ['Поле', 'Тип', 'Ограничения', 'Описание'], rows,
              widths=[3.7, 2.2, 5.6, 5.0], size=10)

    # ------------------------------------------------------------------ ПРИЛОЖЕНИЕ В
    appendix('В', 'Скрипты создания базы данных')
    para('Скрипт создания таблиц предметной области (файл create_restaurant_network.sql):', indent=False)
    listing(src('create_restaurant_network.sql'), size=9)
    para('Скрипт создания служебных таблиц приложения (файл lr78/sql/lr78_app_schema.sql):', indent=False)
    listing(src('lr78/sql/lr78_app_schema.sql'), size=9)

    # ------------------------------------------------------------------ ПРИЛОЖЕНИЕ Г
    appendix('Г', 'Исходные тексты основных модулей программы')
    para('Полные тексты всех модулей находятся в папке lr78/src. Ниже приведены основные файлы.', indent=False)
    for rel in ['lr78/src/RestaurantIS.App/ModuleLoader.cs', 'lr78/src/RestaurantIS.App/MainWindow.cs',
                'lr78/src/RestaurantIS.Core/Security.cs', 'lr78/src/RestaurantIS.Core/Session.cs',
                'lr78/src/RestaurantIS.Core/Module.cs', 'lr78/src/Modules/Docs/Documents.cs']:
        p = para(f'Файл {rel[5:]}:', indent=False, keep=True)
        listing(src(rel), size=9)

    # ------------------------------------------------------------------ список источников
    prev_p = p_src_anchor
    first = True
    for i, k in enumerate(S.src_order, 1):
        if first:
            add_inline(p_src_anchor, f'{i}. {SOURCES[k]}')
            first = False
            continue
        np_ = copy.deepcopy(p_src_anchor._p)
        for r in list(np_.findall(qn('w:r'))):
            np_.remove(r)
        prev_p._p.addnext(np_)
        newp = Paragraph(np_, prev_p._parent)
        add_inline(newp, f'{i}. {SOURCES[k]}')
        prev_p = newp
    unused = set(SOURCES) - set(S.src_order)
    assert not unused, unused

    # ------------------------------------------------------------------ реферат: сведения об отчёте
    set_run_font(p_info.add_run('Отчёт '), 14)
    field_run(p_info, 'NUMPAGES', str(json.load(open(PAGES_JSON)).get('pages', 80)) if os.path.exists(PAGES_JSON) else '80')
    set_run_font(p_info.add_run(f' с., {S.n_fig_total} рис., {S.n_tab_total} табл., {len(S.src_order)} источн., '
                                f'{len(S.apps)} прил.'), 14)

    # ------------------------------------------------------------------ оглавление (заполнитель до обновления поля)
    heads = []
    for p in doc.paragraphs:
        if p.style.name in ('Heading 1', 'Heading 2', 'Heading 3'):
            heads.append((int(p.style.name[-1]), p.text.replace('\n', ' ')))
    runs = toc_p.runs
    ph_run = next(r for r in runs if r.text == 'TOC_PLACEHOLDER')
    pages = json.load(open(PAGES_JSON, encoding='utf-8')) if os.path.exists(PAGES_JSON) else {}
    def toc_text(t):
        return t + ('\t' + str(pages['entries'][t]) if t in pages.get('entries', {}) else '')
    ph_run.text = toc_text(heads[0][1])
    set_run_font(ph_run, 14)
    toc_p.style = doc.styles['toc 1']
    prev_p = toc_p
    for lvl, text in heads[1:]:
        np_ = copy.deepcopy(prev_p._p)
        for r in list(np_.findall(qn('w:r'))):
            np_.remove(r)
        prev_p._p.addnext(np_)
        newp = Paragraph(np_, prev_p._parent)
        newp.style = doc.styles[f'toc {lvl}']
        set_run_font(newp.add_run(toc_text(text)), 14)
        prev_p = newp
    end_run = runs[-1]._r
    end_run.getparent().remove(end_run)
    prev_p._p.append(end_run)
    return S


pass1 = build()
pass2 = build(pass1)
assert pass1.fignum == pass2.fignum
doc.save(OUT)
print('saved', OUT)
print('figures', pass2.n_fig_total, 'tables', pass2.n_tab_total, 'formulas', pass2.frm, 'sources', len(pass2.src_order))
