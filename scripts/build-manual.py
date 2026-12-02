from __future__ import annotations

from pathlib import Path
import struct
import sys
from xml.etree import ElementTree
from xml.sax.saxutils import escape

from PIL import Image as PillowImage, ImageDraw, ImageFont

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER, TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle, getSampleStyleSheet
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (
    BaseDocTemplate,
    SimpleDocTemplate,
    Flowable,
    Frame,
    Image,
    KeepTogether,
    PageBreak,
    PageTemplate,
    Paragraph,
    Spacer,
    Table,
    TableStyle,
)


ROOT = Path(__file__).resolve().parents[1]
PROJECT_FILE = ROOT / "src" / "YtecStickyNote" / "YtecStickyNote.csproj"
APP_VERSION = ElementTree.parse(PROJECT_FILE).findtext("./PropertyGroup/Version")
if not APP_VERSION:
    raise ValueError(f"Application version missing from {PROJECT_FILE}")
OUTPUT_DIR = ROOT / "output" / "pdf"
OUTPUT_PATH = OUTPUT_DIR / "罫彩_操作説明書.pdf"
SCREENSHOTS = ROOT / "docs" / "screenshots"
SCREENSHOT_PATH = SCREENSHOTS / "note-ja.png"
ICON_PATH = ROOT / "src" / "YtecStickyNote" / "Assets" / "app-icon.png"

FONT_REGULAR = Path(r"C:\Windows\Fonts\YuGothR.ttc")
FONT_BOLD = Path(r"C:\Windows\Fonts\YuGothB.ttc")

NAVY = colors.HexColor("#0A2540")
BLUE = colors.HexColor("#155B8D")
PALE_BLUE = colors.HexColor("#EAF5FC")
YELLOW = colors.HexColor("#FFD84D")
PALE_YELLOW = colors.HexColor("#FFF8D9")
SAKURA = colors.HexColor("#FFF0F5")
PINK = colors.HexColor("#E76891")
INK = colors.HexColor("#203241")
MUTED = colors.HexColor("#526A7A")
LINE = colors.HexColor("#C9DCE8")
WHITE = colors.white


def read_embedding_flags(path: Path) -> int:
    data = path.read_bytes()
    if len(data) < 12:
        raise ValueError(f"フォントファイルが短すぎます: {path}")

    sfnt_offset = 0
    if data[:4] == b"ttcf":
        if len(data) < 16:
            raise ValueError(f"TTCヘッダーが不正です: {path}")
        sfnt_offset = struct.unpack_from(">I", data, 12)[0]

    table_count = struct.unpack_from(">H", data, sfnt_offset + 4)[0]
    for index in range(table_count):
        record_offset = sfnt_offset + 12 + (index * 16)
        if data[record_offset : record_offset + 4] != b"OS/2":
            continue
        table_offset = struct.unpack_from(">I", data, record_offset + 8)[0]
        return struct.unpack_from(">H", data, table_offset + 8)[0]

    raise ValueError(f"フォントにOS/2テーブルがありません: {path}")


def validate_document_embedding(path: Path) -> None:
    flags = read_embedding_flags(path)
    disallowed = flags & (0x0002 | 0x0100 | 0x0200)
    if disallowed:
        raise PermissionError(
            f"文書へのサブセット埋め込みが許可されていないフォントです: {path} "
            f"(OS/2.fsType=0x{flags:04X})"
        )


def register_fonts() -> None:
    missing = [str(path) for path in (FONT_REGULAR, FONT_BOLD) if not path.exists()]
    if missing:
        raise FileNotFoundError(f"操作説明書に必要なフォントが見つかりません: {', '.join(missing)}")

    for font_path in (FONT_REGULAR, FONT_BOLD):
        validate_document_embedding(font_path)

    pdfmetrics.registerFont(TTFont("YuGothic", str(FONT_REGULAR)))
    pdfmetrics.registerFont(TTFont("YuGothic-Bold", str(FONT_BOLD)))
    pdfmetrics.registerFontFamily(
        "YuGothic",
        normal="YuGothic",
        bold="YuGothic-Bold",
        italic="YuGothic",
        boldItalic="YuGothic-Bold",
    )


def create_styles() -> dict[str, ParagraphStyle]:
    sample = getSampleStyleSheet()
    base = dict(
        wordWrap="CJK",
        splitLongWords=True,
        allowWidows=0,
        allowOrphans=0,
    )
    return {
        "cover_kicker": ParagraphStyle(
            "CoverKicker",
            parent=sample["Normal"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=11,
            leading=16,
            alignment=TA_CENTER,
            textColor=BLUE,
        ),
        "cover_title": ParagraphStyle(
            "CoverTitle",
            parent=sample["Title"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=34,
            leading=42,
            alignment=TA_CENTER,
            textColor=NAVY,
            spaceAfter=4 * mm,
        ),
        "cover_subtitle": ParagraphStyle(
            "CoverSubtitle",
            parent=sample["Normal"],
            **base,
            fontName="YuGothic",
            fontSize=13,
            leading=22,
            alignment=TA_CENTER,
            textColor=MUTED,
        ),
        "page_title": ParagraphStyle(
            "PageTitle",
            parent=sample["Heading1"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=21,
            leading=28,
            textColor=NAVY,
            spaceAfter=5 * mm,
        ),
        "section": ParagraphStyle(
            "Section",
            parent=sample["Heading2"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=13,
            leading=19,
            textColor=BLUE,
            spaceBefore=3 * mm,
            spaceAfter=2 * mm,
        ),
        "body": ParagraphStyle(
            "Body",
            parent=sample["BodyText"],
            **base,
            fontName="YuGothic",
            textColor=INK,
            fontSize=9.5,
            leading=16,
            spaceAfter=2 * mm,
        ),
        "small": ParagraphStyle(
            "Small",
            parent=sample["BodyText"],
            **base,
            fontName="YuGothic",
            fontSize=8.1,
            leading=13,
            textColor=MUTED,
        ),
        "card_title": ParagraphStyle(
            "CardTitle",
            parent=sample["Heading3"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=11,
            leading=16,
            textColor=NAVY,
            spaceAfter=1.5 * mm,
        ),
        "card_body": ParagraphStyle(
            "CardBody",
            parent=sample["BodyText"],
            **base,
            fontName="YuGothic",
            textColor=INK,
            fontSize=8.7,
            leading=14,
        ),
        "number": ParagraphStyle(
            "Number",
            parent=sample["Normal"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=10,
            leading=14,
            alignment=TA_CENTER,
            textColor=NAVY,
        ),
        "label": ParagraphStyle(
            "Label",
            parent=sample["Normal"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=8,
            leading=11,
            textColor=BLUE,
        ),
        "button": ParagraphStyle(
            "Button",
            parent=sample["Normal"],
            **base,
            fontName="YuGothic-Bold",
            fontSize=8.5,
            leading=12,
            alignment=TA_CENTER,
            textColor=NAVY,
        ),
        "toc": ParagraphStyle(
            "Toc",
            parent=sample["BodyText"],
            **base,
            fontName="YuGothic",
            textColor=INK,
            fontSize=9,
            leading=16,
        ),
    }


class LinedPaper(Flowable):
    def __init__(self, width: float, height: float) -> None:
        super().__init__()
        self.width = width
        self.height = height

    def draw(self) -> None:
        canvas = self.canv
        canvas.saveState()
        canvas.setFillColor(PALE_YELLOW)
        canvas.roundRect(0, 0, self.width, self.height, 5 * mm, fill=1, stroke=0)
        canvas.setStrokeColor(colors.HexColor("#D5DFE6"))
        canvas.setLineWidth(0.45)
        y = self.height - 12 * mm
        while y > 8 * mm:
            canvas.line(8 * mm, y, self.width - 8 * mm, y)
            y -= 8 * mm
        canvas.setStrokeColor(PINK)
        canvas.setLineWidth(1)
        canvas.line(23 * mm, 8 * mm, 23 * mm, self.height - 8 * mm)
        canvas.restoreState()


def fit_image(path: Path, max_width: float, max_height: float) -> Image:
    image = Image(str(path))
    scale = min(max_width / image.imageWidth, max_height / image.imageHeight)
    image.drawWidth = image.imageWidth * scale
    image.drawHeight = image.imageHeight * scale
    return image


def card(title: str, body: str, styles: dict[str, ParagraphStyle], background=WHITE) -> Table:
    content = [
        Paragraph(title, styles["card_title"]),
        Paragraph(body, styles["card_body"]),
    ]
    table = Table([[content]], colWidths=[80 * mm])
    table.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, -1), background),
                ("BOX", (0, 0), (-1, -1), 0.6, LINE),
                ("LEFTPADDING", (0, 0), (-1, -1), 4 * mm),
                ("RIGHTPADDING", (0, 0), (-1, -1), 4 * mm),
                ("TOPPADDING", (0, 0), (-1, -1), 3.5 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 3.5 * mm),
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
            ]
        )
    )
    return table


def two_cards(
    left_title: str,
    left_body: str,
    right_title: str,
    right_body: str,
    styles: dict[str, ParagraphStyle],
    left_background=WHITE,
    right_background=WHITE,
) -> Table:
    table = Table(
        [[card(left_title, left_body, styles, left_background), card(right_title, right_body, styles, right_background)]],
        colWidths=[84 * mm, 84 * mm],
        hAlign="LEFT",
    )
    table.setStyle(
        TableStyle(
            [
                ("LEFTPADDING", (0, 0), (-1, -1), 0),
                ("RIGHTPADDING", (0, 0), (-1, -1), 0),
                ("TOPPADDING", (0, 0), (-1, -1), 0),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 0),
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
            ]
        )
    )
    return table


def step_row(
    number: int,
    title: str,
    body: str,
    styles: dict[str, ParagraphStyle],
    text_width: float = 152 * mm,
) -> Table:
    number_cell = Table([[Paragraph(str(number), styles["number"])]], colWidths=[9 * mm], rowHeights=[9 * mm])
    number_cell.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, -1), YELLOW),
                ("BOX", (0, 0), (-1, -1), 0, YELLOW),
                ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
                ("LEFTPADDING", (0, 0), (-1, -1), 0),
                ("RIGHTPADDING", (0, 0), (-1, -1), 0),
                ("TOPPADDING", (0, 0), (-1, -1), 0),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 0),
            ]
        )
    )
    text = [Paragraph(title, styles["card_title"]), Paragraph(body, styles["card_body"])]
    row = Table([[number_cell, text]], colWidths=[13 * mm, text_width])
    row.setStyle(
        TableStyle(
            [
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 0),
                ("RIGHTPADDING", (0, 0), (-1, -1), 0),
                ("TOPPADDING", (0, 0), (-1, -1), 1.5 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 2.5 * mm),
            ]
        )
    )
    return row


def bullet(text: str, styles: dict[str, ParagraphStyle], color=BLUE) -> Table:
    dot = Table([[""]], colWidths=[2.5 * mm], rowHeights=[2.5 * mm])
    dot.setStyle(TableStyle([("BACKGROUND", (0, 0), (-1, -1), color)]))
    row = Table([[dot, Paragraph(text, styles["body"])]], colWidths=[7 * mm, 160 * mm])
    row.setStyle(
        TableStyle(
            [
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 0),
                ("RIGHTPADDING", (0, 0), (-1, -1), 0),
                ("TOPPADDING", (0, 0), (0, 0), 4.2),
                ("TOPPADDING", (1, 0), (1, 0), 0),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 0),
            ]
        )
    )
    return row


def note_box(title: str, body: str, styles: dict[str, ParagraphStyle], warning: bool = False) -> Table:
    accent = PINK if warning else BLUE
    background = SAKURA if warning else PALE_BLUE
    table = Table(
        [[Paragraph(title, styles["card_title"]), Paragraph(body, styles["card_body"])]],
        colWidths=[35 * mm, 130 * mm],
    )
    table.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, -1), background),
                ("LINEBEFORE", (0, 0), (0, -1), 3, accent),
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 4 * mm),
                ("RIGHTPADDING", (0, 0), (-1, -1), 4 * mm),
                ("TOPPADDING", (0, 0), (-1, -1), 3 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 3 * mm),
            ]
        )
    )
    return table


def draw_page(canvas, doc) -> None:
    page = canvas.getPageNumber()
    width, height = A4
    canvas.saveState()
    canvas.setFillColor(WHITE)
    canvas.rect(0, 0, width, height, fill=1, stroke=0)
    canvas.setFillColor(YELLOW)
    canvas.rect(0, height - 5 * mm, width, 5 * mm, fill=1, stroke=0)
    canvas.setFillColor(NAVY)
    canvas.setFont("YuGothic-Bold", 7.5)
    canvas.drawString(20 * mm, 11 * mm, "罫彩 操作説明書")
    canvas.setFont("YuGothic", 7.5)
    canvas.setFillColor(MUTED)
    canvas.drawRightString(width - 20 * mm, 11 * mm, f"{APP_VERSION}  |  {page}")
    canvas.setStrokeColor(LINE)
    canvas.setLineWidth(0.4)
    canvas.line(20 * mm, 16 * mm, width - 20 * mm, 16 * mm)
    canvas.restoreState()


def build_story(styles: dict[str, ParagraphStyle]) -> list:
    story: list = []

    # 1. Cover and quick start
    story.append(Spacer(1, 11 * mm))
    cover_icon = fit_image(ICON_PATH, 27 * mm, 27 * mm)
    icon_table = Table([[cover_icon]], colWidths=[170 * mm])
    icon_table.setStyle(TableStyle([("ALIGN", (0, 0), (-1, -1), "CENTER")]))
    story.append(icon_table)
    story.append(Spacer(1, 4 * mm))
    story.append(Paragraph("WINDOWS専用フリーソフト", styles["cover_kicker"]))
    story.append(Paragraph("罫彩", styles["cover_title"]))
    story.append(Paragraph("ノートの書き心地と、デスクトップ付箋の手軽さをひとつに。", styles["cover_subtitle"]))
    story.append(Spacer(1, 8 * mm))

    quick_start = [
        Paragraph("ポータブル版を使い始める", styles["card_title"]),
        step_row(1, "ZIPを展開する", "ダウンロードしたZIPを右クリックし、［すべて展開］を選びます。ZIPの中から直接起動しないでください。", styles, 143 * mm),
        step_row(2, "Keisai.exe を起動する", "展開したフォルダー内の Keisai.exe をダブルクリックします。インストール作業はありません。", styles, 143 * mm),
        step_row(3, "文章を入力する", "赤い縦罫線の右側をクリックして入力します。内容や装飾は自動で保存されます。", styles, 143 * mm),
    ]
    quick_table = Table([[quick_start]], colWidths=[169 * mm])
    quick_table.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, -1), PALE_YELLOW),
                ("BOX", (0, 0), (-1, -1), 0.8, YELLOW),
                ("LEFTPADDING", (0, 0), (-1, -1), 6 * mm),
                ("RIGHTPADDING", (0, 0), (-1, -1), 6 * mm),
                ("TOPPADDING", (0, 0), (-1, -1), 5 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 4 * mm),
            ]
        )
    )
    story.append(quick_table)
    story.append(Paragraph("Store版はスタートメニューから開きます。本書は罫彩1.7.0の操作を説明します。", styles["body"]))
    story.append(Spacer(1, 6 * mm))
    story.append(
        note_box(
            "最初の起動時",
            "ポータブル版はY-TECの自己署名です。一般の認証局による署名ではないため、Windowsの警告が表示される場合があります。配布ページのSHA-256とZIPの値も確認してください。",
            styles,
            warning=True,
        )
    )
    story.append(Spacer(1, 6 * mm))
    story.append(Paragraph(f"Windows 10 / 11（64-bit）　　{APP_VERSION} 対応・2026年12月2日改訂", styles["small"]))
    story.append(PageBreak())

    # 2. Screen overview
    story.append(Paragraph("画面の見かた", styles["page_title"]))
    screenshot = fit_image(SCREENSHOT_PATH, 88 * mm, 126 * mm)
    screenshot_table = Table([[screenshot]], colWidths=[92 * mm])
    screenshot_table.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, -1), colors.HexColor("#304757")),
                ("BOX", (0, 0), (-1, -1), 0.6, NAVY),
                ("LEFTPADDING", (0, 0), (-1, -1), 2 * mm),
                ("RIGHTPADDING", (0, 0), (-1, -1), 2 * mm),
                ("TOPPADDING", (0, 0), (-1, -1), 2 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 2 * mm),
                ("ALIGN", (0, 0), (-1, -1), "CENTER"),
            ]
        )
    )
    descriptions = [
        step_row(1, "タイトルバー", "ドラッグで好きな場所へ移動できます。ピンを押すと常に手前に表示します。", styles, 55 * mm),
        step_row(2, "書式ツールバー", "フォント、サイズ、色、太字などを選択範囲や現在位置へ適用します。", styles, 55 * mm),
        step_row(3, "ノート本文", "文字の下端が罫線へ自然に合い、赤い縦罫線より右側へ入力されます。", styles, 55 * mm),
        step_row(4, "ページと背景", "前後ボタンでページを切り替え、ページごとに10種類の背景を選択できます。", styles, 55 * mm),
        step_row(5, "配置と設定", "［配置］で画面と位置を選びます。履歴や移行は［設定］→［保存先］で開きます。", styles, 55 * mm),
    ]
    overview = Table([[screenshot_table, descriptions]], colWidths=[96 * mm, 72 * mm])
    overview.setStyle(
        TableStyle(
            [
                ("VALIGN", (0, 0), (-1, -1), "TOP"),
                ("LEFTPADDING", (0, 0), (-1, -1), 0),
                ("RIGHTPADDING", (0, 0), (-1, -1), 0),
                ("TOPPADDING", (0, 0), (-1, -1), 0),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 0),
            ]
        )
    )
    story.append(overview)
    position = Table([[fit_image(SCREENSHOTS / "position-ja.png", 65 * mm, 31 * mm),
                       Paragraph("［配置］を開き、上の欄でディスプレイを選びます。9個のボタンのいずれかを押すと、画面の端を選ぶと作業領域の端にそろいます。", styles["body"])]],
                     colWidths=[70 * mm, 98 * mm])
    position.setStyle(TableStyle([("VALIGN", (0, 0), (-1, -1), "MIDDLE")]))
    story.append(position)
    story.append(Paragraph("設定と付箋の高さ", styles["section"]))
    story.append(Paragraph("長文は通常スクロールします。［設定］で自動拡張を選ぶと、作業領域の下端まで付箋が下に伸びます。", styles["body"]))
    story.append(Paragraph("初回はWindowsの表示言語が日本語なら日本語、それ以外なら英語です。［設定］→［言語 / Language］から選び、通知領域の［終了］で閉じて起動し直すと反映されます。", styles["body"]))
    story.append(Spacer(1, 5 * mm))
    story.append(
        note_box(
            "閉じる・最小化",
            "［×］や最小化を押すと、アプリは終了せずタスクトレイへ隠れます。トレイアイコンを右クリックし［終了］を選ぶと完全に閉じます。",
            styles,
        )
    )
    story.append(PageBreak())

    # 3. Editing
    story.append(Paragraph("文章を書く・整える", styles["page_title"]))
    story.append(Paragraph("書式ツールバー", styles["section"]))
    story.append(Paragraph("左から太字・斜体・下線・取り消し線、中央揃え、箇条書き、取り消し・やり直し、文字装飾クリア、検索、日時を挿入する時計ボタンと続きます。フォント・サイズ・文字色の欄はウィンドウ幅に合わせて折り返されます。", styles["body"]))
    story.append(Spacer(1, 4 * mm))
    story.append(
        two_cards(
            "選択した文字を変更",
            "文字をドラッグして選択し、フォント・サイズ・色または装飾ボタンを選びます。",
            "これから入力する文字を変更",
            "選択範囲がない状態で書式を選ぶと、カーソル位置から入力する文字へ反映されます。",
            styles,
            PALE_BLUE,
            PALE_YELLOW,
        )
    )
    story.append(Paragraph("カーソル位置の書式がツールバーに反映", styles["section"]))
    story.append(
        Paragraph(
            "カーソルを移動したり文字を選択したりすると、その位置のフォント・サイズ・文字色・装飾状態がツールバーへ表示されます。続けて別の範囲を同じサイズや色へ変更するときも、現在の状態を確認してから操作できます。",
            styles["body"],
        )
    )
    story.append(Paragraph("フォントを選ぶ", styles["section"]))
    story.append(bullet("PCにインストールされているフォントを一覧から選べます。", styles))
    story.append(bullet("よく使われる書体は、インストールされていれば一覧の上部に星印付きで表示されます。", styles))
    story.append(bullet("別のPCに同じフォントがない場合、表示が置き換わることがあります。", styles, PINK))
    story.append(Paragraph("中央揃え", styles["section"]))
    story.append(Paragraph("中央揃えにしたい段落へカーソルを置くか、複数段落を選択して［中央］ボタンを押します。もう一度押すと解除できます。", styles["body"]))
    story.append(Paragraph("箇条書き", styles["section"]))
    story.append(bullet("項目にしたい段落へカーソルを置き、［箇条書き］ボタンを押します。", styles))
    story.append(bullet("Enterで次の項目を作成します。空の項目でEnterを押すと箇条書きを終了します。", styles))
    story.append(bullet("長い項目は2行目以降も文字の開始位置へ自然に揃います。", styles))
    story.append(bullet("同じ項目の中だけで改行したいときは Shift + Enter を押します。", styles))
    story.append(Paragraph("検索・装飾クリア・貼り付け", styles["section"]))
    story.append(bullet("Ctrl+Fで検索を開きます。［全ページ］にチェックを入れ、抜粋を選ぶと、そのページの一致箇所に移動します。検索欄でEnter／Shift+Enter、または検索中にF3／Shift+F3で次／前へ進み、Escで閉じます。", styles))
    story.append(bullet("［T×］は選択文字のフォント・サイズ・色・太字などだけを既定へ戻し、箇条書きや中央揃えは維持します。", styles))
    story.append(bullet("Ctrl + Shift + Vは、コピー元の書式を付けず文字と改行だけを貼り付けます。", styles))
    story.append(Spacer(1, 3 * mm))
    story.append(bullet("ツールバーの時計ボタン「日付・時刻を挿入」またはCtrl+Shift+Dで、カーソル位置に現在日時を挿入します。選択中の文字は日時に置き換わります。", styles))
    story.append(note_box("取り消し", "ページを切り替えて戻っても、起動中はそのページでCtrl+Z（元に戻す）・Ctrl+Y（やり直す）が使えます。別の付箋を開くと編集履歴はリセットされます。", styles))
    story.append(PageBreak())

    # 4. Background and persistence
    story.append(Paragraph("背景・保存・持ち運び", styles["page_title"]))
    story.append(Paragraph("ページを切り替える", styles["section"]))
    story.append(bullet("［前へ］［次へ］で、同じウィンドウのままページを切り替えます。", styles))
    story.append(bullet("［＋］は現在ページの次へ空ページを追加し、現在ページと同じ背景を引き継ぎます。", styles))
    story.append(bullet("［－］は確認後に表示中のページを削除します。最後の1ページは削除できません。", styles))
    story.append(bullet("本文、文字装飾、背景はページごとに独立して保存されます。", styles))
    story.append(Paragraph("10種類の背景", styles["section"]))
    swatches = [
        ("レモン", "#FFF9CD"),
        ("さくら", "#FFEFF4"),
        ("ミント", "#EEF9ED"),
        ("空", "#EDF7FF"),
        ("アイボリー", "#FAF5EA"),
        ("ラベンダー", "#F5F0FF"),
        ("ピーチ", "#FFF0E6"),
        ("アクア", "#EAF9F8"),
        ("グレー", "#F3F4F5"),
        ("モカ", "#F4ECE4"),
    ]
    swatch_cells = []
    for name, color in swatches:
        cell = Table([[""], [Paragraph(name, styles["button"])]], colWidths=[31.5 * mm], rowHeights=[12 * mm, 7 * mm])
        cell.setStyle(
            TableStyle(
                [
                    ("BACKGROUND", (0, 0), (0, 0), colors.HexColor(color)),
                    ("BOX", (0, 0), (-1, -1), 0.5, LINE),
                    ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
                    ("TOPPADDING", (0, 0), (-1, -1), 0),
                    ("BOTTOMPADDING", (0, 0), (-1, -1), 0),
                ]
            )
        )
        swatch_cells.append(cell)
    swatch_table = Table([swatch_cells[:5], swatch_cells[5:]], colWidths=[33.5 * mm] * 5)
    swatch_table.setStyle(
        TableStyle(
            [
                ("LEFTPADDING", (0, 0), (-1, -1), 0),
                ("RIGHTPADDING", (0, 0), (-1, -1), 0),
                ("TOPPADDING", (0, 0), (-1, -1), 1.5 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 1.5 * mm),
                ("ALIGN", (0, 0), (-1, -1), "CENTER"),
            ]
        )
    )
    story.append(swatch_table)
    story.append(Paragraph("保存は自動", styles["section"]))
    story.append(
        Paragraph(
            "本文・装飾・背景は選択した保存先へ自動保存されます。標準はポータブル版がアプリ横のdata、Store版がLocalState内のdataです。位置設定は各版の標準のdataに残ります。",
            styles["body"],
        )
    )
    story.append(
        two_cards(
            "主な保存ファイル",
            "選択した保存先: sticky-note.json<br/>標準のdata: window-state.json",
            "バックアップ",
            "各保存ファイルの直前データを .bak または backup.json として残します。",
            styles,
            PALE_BLUE,
            PALE_YELLOW,
        )
    )
    story.append(
        Paragraph(
            "位置とサイズは、モニター数・配置・解像度・作業領域・拡大率の組み合わせごとに最大12件保存します。自宅と職場で異なる位置を使い分けられます。",
            styles["body"],
        )
    )
    story.append(Paragraph("保存先を変える・Store版とポータブル版の間で移行する", styles["section"]))
    story.append(step_row(1, "移行元で空フォルダーへコピー", "［設定］→［保存先］→［空のフォルダーにコピーして切り替える…］で空フォルダーを指定します。本文・書式・背景・バックアップ・履歴を照合して切り替え、移行元にも残します。", styles))
    story.append(step_row(2, "移行先で既存の付箋を開く", "元の罫彩をトレイから終了します。移行先の版で［設定］→［保存先］→［既存の付箋を開く…］を選び、コピーしたフォルダーとページ数を確認します。逆方向も同じ手順です。", styles))
    story.append(Paragraph("ポータブル版を持ち運ぶ場合は実行フォルダー一式もコピーします。外部の本文フォルダーは移動先のPCで指定し直してください。", styles["body"]))
    story.append(PageBreak())

    story.append(Paragraph("Google Driveでの編集と復元", styles["page_title"]))
    story.append(Paragraph("別のPCで続きを書く前に、両方でDriveの同期が終わったことを確認します。保存先が一時的に使用中の間は［未保存］と表示され、書きかけは画面に残ります。解除後は自動で保存を再試行します。起動時に正本を読み込めなかった場合は、解除後に［設定］→［保存先］→［現在の付箋を読み直す…］を選びます。", styles["body"]))
    story.append(note_box("他PCから更新が届いたら", "上書きが止まった場合は手元の入力を空フォルダーへコピーして保全します。オフラインで双方が編集した場合は、両PCのデータフォルダーを別々に保全してから履歴を比較してください。", styles, warning=True))
    story.append(Paragraph("［設定］→［保存先］→［保存履歴を開く…］", styles["section"]))
    story.append(fit_image(SCREENSHOTS / "history-ja.png", 164 * mm, 98 * mm))
    story.append(Paragraph("作例・元ファイルのパスは省略。上の一覧で保存日時・ページ数・本文の先頭を比較し、行を選ぶと下に各ページの抜粋が出ます。［他の履歴を追加…］で別PCのファイルも比較できます。", styles["small"]))
    story.append(bullet("1ページだけ戻すには、下のページを選んで［選んだページを末尾に追加］を押します。現在の付箋に書式・背景ごと追加されます。", styles))
    story.append(bullet("付箋全体を戻すには［全ページを別の場所に復元…］を選び、空のフォルダーを指定します。確認後、復元先に切り替わります。", styles))
    story.append(bullet("履歴の件数と合計容量は履歴フォルダー全体の値です。Windows終了直前の未保存分は、次の起動時に［終了時の復旧コピーを選ぶ…］から同じ操作で確認できます。", styles))
    story.append(PageBreak())

    # 5. Tray and autostart
    story.append(Paragraph("タスクトレイ・自動起動", styles["page_title"]))
    story.append(Paragraph("タスクトレイで常駐", styles["section"]))
    icon = fit_image(ICON_PATH, 18 * mm, 18 * mm)
    tray_table = Table(
        [[icon, [
            Paragraph("表示する", styles["card_title"]),
            Paragraph("通知領域（タスクトレイ）の罫彩アイコンをダブルクリックします。", styles["card_body"]),
            Spacer(1, 2 * mm),
            Paragraph("完全に終了する", styles["card_title"]),
            Paragraph("罫彩アイコンを右クリックし、［終了］を選びます。", styles["card_body"]),
        ]]],
        colWidths=[27 * mm, 138 * mm],
    )
    tray_table.setStyle(
        TableStyle(
            [
                ("BACKGROUND", (0, 0), (-1, -1), PALE_YELLOW),
                ("BOX", (0, 0), (-1, -1), 0.7, YELLOW),
                ("VALIGN", (0, 0), (-1, -1), "MIDDLE"),
                ("LEFTPADDING", (0, 0), (-1, -1), 5 * mm),
                ("RIGHTPADDING", (0, 0), (-1, -1), 5 * mm),
                ("TOPPADDING", (0, 0), (-1, -1), 4 * mm),
                ("BOTTOMPADDING", (0, 0), (-1, -1), 4 * mm),
            ]
        )
    )
    story.append(tray_table)
    story.append(Paragraph("Windows起動時に自動起動", styles["section"]))
    story.append(
        Paragraph(
            "［設定］にある［自動起動］へチェックを入れると、Windowsへのサインイン後に罫彩を起動する登録を行います。登録は利用者が明示的にチェックしたときだけ実行されます。解除するときはチェックを外します。",
            styles["body"],
        )
    )
    story.append(Paragraph("Microsoft Store版はWindows標準のStartupTaskを使用します。以下のGoogle Drive待機説明はポータブル版が対象です。", styles["small"]))
    story.append(step_row(1, "罫彩を使いたい場所へ置く", "USBメモリではなく、普段Windows起動時に接続される場所を推奨します。", styles))
    story.append(step_row(2, "［自動起動］へチェックを入れる", "Store版でWindowsの確認が出たら内容を読み、登録状態を確認します。", styles))
    story.append(step_row(3, "移動したら登録し直す", "アプリのフォルダーを移動した場合は、いったん解除してから新しい場所で再登録してください。", styles))
    story.append(Paragraph("Google Drive上から自動起動する場合", styles["section"]))
    story.append(
        Paragraph(
            "ポータブル版では、Y-TEC署名の実行ファイル一覧と全EXE・DLL・ランタイム設定のSHA-256を検証してから、罫彩本体と自己完結ランタイムをGoogle Drive外のWindowsローカル領域へコピーし、その罫彩本体を直接自動起動します。旧専用補助EXEは使用しません。Google Drive上のコードは自動起動せず、本文は選択した保存先から、位置設定は標準のdataから読み込みます。保存先と既存データを実際に読み書きできる状態が3秒間安定するまで最大10分待ち、準備できなければその回はエラーを表示せず終了します。",
            styles["body"],
        )
    )
    story.append(
        Paragraph(
            "旧補助EXE方式の自動起動登録を検出すると、ローカル罫彩本体方式へ更新するか、古い登録を解除するかを確認します。［はい］で更新、［いいえ］で解除します。旧版で［自動起動］をオフにしてから新版へ入れ替え、手動起動後に再登録する方法が最も安全です。",
            styles["small"],
        )
    )
    story.append(
        note_box(
            "セキュリティ製品",
            "自動起動登録はWindowsの設定を変更するため、セキュリティ製品が確認や警告を表示する場合があります。許可できない環境では自動起動を使わず、手動起動または職場の管理者が指定する方法をご利用ください。",
            styles,
            warning=True,
        )
    )
    story.append(PageBreak())

    # 6. Troubleshooting and specifications
    story.append(Paragraph("困ったときは", styles["page_title"]))
    troubleshooting = [
        ("起動しても画面が見えない", "モニター構成ごとの位置を復元し、画面外なら接続中の画面内へ自動補正します。まずトレイアイコンをダブルクリックしてください。"),
        ("外部モニターの復帰後に位置が変わる", "1.5.3以降は構成が安定してから保存済みの位置とサイズを復元します。復帰後2秒ほど待ってからご確認ください。"),
        ("保存した文章が見つからない", "［設定］→［保存先］→［現在のフォルダーを開く］で保存先を確認し、別ページや保存履歴も確認してください。"),
        ("Google Driveから自動起動しない", "サインインと同期が完了しているか、ファイルをローカルで利用できるか確認してください。10分を超えた場合は手動で起動してください。"),
        ("フォントの見た目が変わった", "使用したフォントが現在のPCへインストールされているか確認してください。別PCにないフォントは代替表示になることがあります。"),
        ("自動起動を解除したい", "［設定］を開いて［自動起動］のチェックを外します。アプリを移動・削除する前に解除してください。"),
    ]
    for question, answer in troubleshooting:
        table = Table(
            [[Paragraph(question, styles["card_title"]), Paragraph(answer, styles["card_body"])]],
            colWidths=[52 * mm, 113 * mm],
        )
        table.setStyle(
            TableStyle(
                [
                    ("BACKGROUND", (0, 0), (0, 0), PALE_BLUE),
                    ("BACKGROUND", (1, 0), (1, 0), WHITE),
                    ("BOX", (0, 0), (-1, -1), 0.5, LINE),
                    ("INNERGRID", (0, 0), (-1, -1), 0.5, LINE),
                    ("VALIGN", (0, 0), (-1, -1), "TOP"),
                    ("LEFTPADDING", (0, 0), (-1, -1), 4 * mm),
                    ("RIGHTPADDING", (0, 0), (-1, -1), 4 * mm),
                    ("TOPPADDING", (0, 0), (-1, -1), 3 * mm),
                    ("BOTTOMPADDING", (0, 0), (-1, -1), 3 * mm),
                ]
            )
        )
        story.append(table)
        story.append(Spacer(1, 2 * mm))

    story.append(Paragraph("データとプライバシー", styles["section"]))
    story.append(
        Paragraph(
            "罫彩には外部通信、アクセス解析、広告、認証、クラウド同期はありません。入力内容は暗号化しません。本文・履歴は選択した保存先に残ります。終了時の復旧コピーはPC側で、データ移行とは別に管理されます。機密情報の保管には使用せず、必要に応じてバックアップしてください。",
            styles["body"],
        )
    )
    story.append(Paragraph("搭載していない機能", styles["section"]))
    story.append(Paragraph("複数ウィンドウ、印刷、PDF出力、画像添付、共有、アカウント、クラウド同期は搭載していません。", styles["body"]))
    story.append(Spacer(1, 3 * mm))
    story.append(
        note_box(
            "配布・更新情報",
            "最新版、ダウンロード、SHA-256は公式ページで確認できます。<br/><link href='https://ytec.cloudfree.jp/forge/projects/keisai/' color='#155B8D'>https://ytec.cloudfree.jp/forge/projects/keisai/</link>",
            styles,
        )
    )
    story.append(Spacer(1, 6 * mm))
    story.append(Paragraph(f"罫彩 {APP_VERSION}　 操作説明書", styles["cover_kicker"]))

    return story


def main() -> None:
    register_fonts()
    styles = create_styles()

    for required in (SCREENSHOT_PATH, ICON_PATH):
        if not required.exists():
            raise FileNotFoundError(f"操作説明書に必要な画像が見つかりません: {required}")

    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    document = BaseDocTemplate(
        str(OUTPUT_PATH),
        pagesize=A4,
        leftMargin=20 * mm,
        rightMargin=20 * mm,
        topMargin=17 * mm,
        bottomMargin=21 * mm,
        title="罫彩 操作説明書",
        author="Y-TEC",
        subject=f"Windows専用フリーソフト 罫彩 {APP_VERSION}の操作説明書",
        creator="Y-TEC",
    )
    frame = Frame(
        document.leftMargin,
        document.bottomMargin,
        document.width,
        document.height,
        id="manual-frame",
        leftPadding=0,
        rightPadding=0,
        topPadding=0,
        bottomPadding=0,
    )
    document.addPageTemplates([PageTemplate(id="manual", frames=[frame], onPage=draw_page)])
    document.build(build_story(styles))
    print(OUTPUT_PATH)


def build_overview(language: str) -> None:
    """Lay out real, native-resolution app captures for the README and release gallery."""
    en = language == "en"
    canvas = PillowImage.new("RGB", (1600, 900), "#FFFDF8")
    draw = ImageDraw.Draw(canvas)
    small = ImageFont.truetype(str(FONT_REGULAR), 24)
    title = ImageFont.truetype(str(FONT_BOLD), 64)
    label = ImageFont.truetype(str(FONT_BOLD), 30)
    draw.rectangle((0, 0, 1599, 11), fill="#F7D66C")
    draw.text((72, 49), "Keisai" if en else "罫彩", font=title, fill="#203241")
    draw.text((72, 143), f"Windows desktop sticky notes  ·  {APP_VERSION}" if en else
              f"Windows デスクトップ付箋　{APP_VERSION}", font=small, fill="#526A7A")
    panels = [
        ("note", 72, "Write and organize pages" if en else "ページを分けてメモを書く"),
        ("history", 744, "Compare and restore saved notes" if en else "履歴を比較して付箋を復元する"),
    ]
    for name, x, heading in panels:
        draw.text((x, 222), heading, font=label, fill="#155B8D")
        with PillowImage.open(SCREENSHOTS / f"{name}-{language}.png") as capture:
            y = 286
            draw.rectangle((x-1, y-1, x+capture.width, y+capture.height), outline="#B8C4CB")
            canvas.paste(capture.convert("RGB"), (x, y))
    canvas.save(SCREENSHOTS / f"overview-{language}.png")


def build_english_manual() -> None:
    source = (ROOT / "docs" / "README-PORTABLE.en.txt").read_text(encoding="utf-8")
    sections = source.strip().split("\n\n")
    styles = getSampleStyleSheet()
    body = ParagraphStyle("GuideText", parent=styles["BodyText"], fontSize=11, leading=15, spaceAfter=6)
    heading = ParagraphStyle("GuideHeading", parent=styles["Heading2"], textColor=BLUE, fontSize=13,
                             spaceBefore=8, spaceAfter=3)
    story = []
    page_titles = {"Getting started with Keisai", "Editing and arranging your note", "Storage and startup", "History and recovery"}
    for section in sections[1:]:
        lines = section.splitlines()
        if section in page_titles:
            if story:
                story.append(PageBreak())
            story.append(Paragraph(f"Keisai for Windows  /  {APP_VERSION}  /  December 2, 2026", styles["Normal"]))
            story.append(Paragraph(escape(section), styles["Title"]))
            if section == "Getting started with Keisai":
                story.append(Paragraph("The screenshots show Keisai 1.7.0.", body))
                story.append(fit_image(SCREENSHOTS / "note-en.png", 120 * mm, 120 * mm))
            elif section == "History and recovery":
                story.append(fit_image(SCREENSHOTS / "history-en.png", 168 * mm, 110 * mm))
                story.append(Paragraph("Sample notes. The original file path is omitted from this image.", body))
        elif len(lines) > 1:
            story.append(Paragraph(escape(lines[0]), heading))
            story.append(Paragraph(escape(" ".join(lines[1:])), body))
        else:
            story.append(Paragraph(escape(section), body))
        if lines[0] == "Window and notification area":
            story.append(fit_image(SCREENSHOTS / "position-en.png", 88 * mm, 55 * mm))
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    target = OUTPUT_DIR / "Keisai-Manual-en.pdf"
    document = SimpleDocTemplate(str(target), pagesize=A4, leftMargin=18*mm, rightMargin=18*mm,
                                 topMargin=16*mm, bottomMargin=16*mm, title="Keisai for Windows - User Guide",
                                 author="Y-TEC")
    def footer(canvas, doc):
        canvas.setFont("Helvetica", 9)
        canvas.setFillColor(MUTED)
        canvas.drawRightString(A4[0] - 18 * mm, 10 * mm, f"Keisai {APP_VERSION} user guide  /  {doc.page}")

    document.build(story, onFirstPage=footer, onLaterPages=footer)
    print(target)


if __name__ == "__main__":
    if "--english-only" not in sys.argv:
        main()
        build_overview("ja")
    build_english_manual()
    build_overview("en")
