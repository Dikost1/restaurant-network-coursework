"""Проверка вёрстки в MS Word (macOS): открывает копию документа, обновляет оглавление, считывает
номера страниц разделов, общее число страниц и страницы начала/конца каждой таблицы.
Результат — kr/build/toc_pages.json (используется build_kr.py для номеров страниц в оглавлении)."""
import json, os, re, subprocess, zipfile

KR = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(os.path.dirname(KR), 'КР_БД_Ермаков_АП426.docx')
TMP = os.path.join(KR, 'build', 'kr_check.docx')
os.makedirs(os.path.dirname(TMP), exist_ok=True)

# копия без w:updateFields, чтобы Word не показывал диалог при открытии
zi = zipfile.ZipFile(SRC)
with zipfile.ZipFile(TMP, 'w', zipfile.ZIP_DEFLATED) as zo:
    for it in zi.infolist():
        b = zi.read(it.filename)
        if it.filename == 'word/settings.xml':
            b = re.sub(rb'<w:updateFields[^>]*/>', b'', b)
        zo.writestr(it, b)

script = f'''
with timeout of 900 seconds
tell application "Microsoft Word"
  open POSIX file "{TMP}"
  delay 5
  set d to active document
  update table of contents 1 of d
  set out to "PAGES " & (compute statistics d statistic statistic pages) & linefeed
  set out to out & "TOC" & linefeed & (content of text object of table of contents 1 of d) & linefeed & "ENDTOC" & linefeed
  repeat with i from 1 to (count of tables of d)
    set tr to text object of table i of d
    set s to start of content of tr
    set e to end of content of tr
    set p1 to get range information (create range d start s end (s + 1)) information type active end page number
    set p2 to get range information (create range d start (e - 1) end e) information type active end page number
    set out to out & "T " & i & " " & p1 & " " & p2 & linefeed
  end repeat
  close d saving no
  return out
end tell
end timeout
'''
out = subprocess.run(['osascript', '-e', script], capture_output=True, text=True, timeout=1000)
if out.returncode:
    raise SystemExit(out.stderr)
text = out.stdout.replace('\r', '\n')
pages = int(re.search(r'PAGES (\d+)', text).group(1))
toc = text.split('TOC\n', 1)[1].split('\nENDTOC', 1)[0]
entries = {}
for line in toc.split('\n'):
    if '\t' in line:
        t, n = line.rsplit('\t', 1)
        entries[t.strip()] = int(n)
split = [(int(a), int(b), int(c)) for a, b, c in re.findall(r'T (\d+) (\d+) (\d+)', text) if b != c]
json.dump({'pages': pages, 'entries': entries}, open(os.path.join(KR, 'build', 'toc_pages.json'), 'w', encoding='utf-8'),
          ensure_ascii=False, indent=1)
os.remove(TMP)
print('страниц:', pages)
print(toc)
print('таблицы, разорванные между страницами:', split or 'нет')
