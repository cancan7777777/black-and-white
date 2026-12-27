"""Prepare local source media and style only the embedded chart data workbook.

Usage: python poster-assets.py extract original-poster.pptx defense.pptx work
The JS builder invokes the workbook step before running the file validators.
No names or project-specific local paths are required in the public source.
"""
import io
from pathlib import Path
import sys
from zipfile import ZipFile


def extract(poster, defense, work):
    work.mkdir(parents=True, exist_ok=True)
    for src, prefix, media in [
        (poster, 'p', [7, 12, 13]),
        (defense, 't', [2, 7]),
    ]:
        with ZipFile(src) as archive:
            for index in media:
                name = f'image{index}.png'
                data = archive.read('ppt/media/' + name)
                target = work / (prefix + name)
                if target.exists() and target.read_bytes() != data:
                    raise ValueError('Use a clean working folder for this source version')
                target.write_bytes(data)


def style_data(source, target, family):
    # The exporter creates a Chart Data sheet with a blank font record.
    # Use the spreadsheet API for that workbook. All slide/chart parts stay byte-identical.
    from openpyxl import load_workbook
    from openpyxl.styles import Font

    with ZipFile(source) as src:
        books = [n for n in src.namelist() if n.endswith('.xlsx')]
        if len(books) != 1:
            raise ValueError('Expected one embedded score workbook')
        book = load_workbook(io.BytesIO(src.read(books[0])))
        sheet = book['Chart Data']
        if [sheet.cell(i, 2).value for i in range(2, 6)] != [21, 67, 130, 210]:
            raise ValueError('Unexpected score series')
        sheet['A1'] = '关卡及计分系数'
        sheet['A7'] = '来源'
        sheet['B7'] = '原海报四关实测累计得分，详见 ppt制作.md'
        sheet['A8'] = '各关得分'
        sheet['B8'] = '21 + 46 + 63 + 80 = 210 分'
        for row in sheet:
            for cell in row:
                if cell.value is not None:
                    cell.font = Font(name=family, size=11, bold=cell.row == 1)
        sheet.column_dimensions['A'].width = 21
        sheet.column_dimensions['B'].width = 48
        binary = io.BytesIO()
        book.save(binary)
        with ZipFile(target, 'w') as dst:
            for member in src.infolist():
                data = binary.getvalue() if member.filename == books[0] else src.read(member)
                dst.writestr(member, data)


if __name__ == '__main__':
    action, a, b, c = sys.argv[1:]
    if action == 'extract':
        extract(Path(a), Path(b), Path(c))
    elif action == 'workbook':
        style_data(Path(a), Path(b), c)
    else:
        raise ValueError('Expected extract or workbook')
