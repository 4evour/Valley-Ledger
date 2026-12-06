"""Extract text/table blocks from captured MediaWiki HTML, without images or execution.

Grouping is presentation-only: this does not invent recipe relations, infer a
missing use, evaluate a player's progress, or claim source facts match all mods.
"""

from __future__ import annotations

import re
from dataclasses import dataclass, field
from html.parser import HTMLParser

VOID = {
    "area",
    "base",
    "br",
    "col",
    "embed",
    "hr",
    "img",
    "input",
    "link",
    "meta",
    "param",
    "source",
    "track",
    "wbr",
}
SKIP_TAGS = {
    "script",
    "style",
    "form",
    "input",
    "select",
    "button",
    "audio",
    "video",
    "iframe",
    "blockquote",
}
SKIP_CLASSES = {
    "toc",
    "navbox",
    "mw-editsection",
    "noprint",
    "printfooter",
    "catlinks",
    "metadata",
    "navigation-not-searchable",
    "error",
    "scribunto-error",
}
EXCLUDED_HEADINGS = {
    "历史",
    "版本历史",
    "你知道吗",
    "提示",
    "小贴士",
    "建议",
    "导航",
}
HEADINGS = {
    "获取": "acquisition",
    "获取方式": "acquisition",
    "获取途径": "acquisition",
    "获得途径": "acquisition",
    "获得方法": "acquisition",
    "获得方式": "acquisition",
    "来源": "acquisition",
    "生长阶段": "specific",
    "作物生长日历": "specific",
    "地点": "acquisition",
    "地图": "acquisition",
    "种植": "acquisition",
    "种子": "acquisition",
    "钓鱼": "acquisition",
    "采集": "acquisition",
    "送礼": "gifts",
    "礼物": "gifts",
    "收集包": "requirements",
    "任务": "requirements",
    "食谱": "uses",
    "用途": "uses",
    "使用": "uses",
    "使用方法": "uses",
    "用法": "uses",
    "打造": "uses",
    "配方": "uses",
    "建筑制作": "uses",
    "捐赠": "requirements",
    "事件": "requirements",
    "熔炼": "processing",
    "建筑": "uses",
    "工具升级": "uses",
    "裁制": "uses",
    "裁缝": "uses",
    "加工": "processing",
    "加工品": "processing",
    "加工产品": "processing",
    "工匠物品": "processing",
    "工匠产品": "processing",
    "产品": "processing",
    "制品": "processing",
    "产物": "processing",
    "回收": "processing",
    "碎骨机": "processing",
    "陈酿价值": "processing",
    "酿造": "processing",
    "腌制": "processing",
    "鱼塘": "specific",
    "参考": "specific",
    "参考资料": "specific",
    "特殊用途": "specific",
}
ACQUISITION_LABELS = {
    "来源",
    "获得来源",
    "获取方式",
    "种子",
    "生长时间",
    "成熟时间",
    "成熟需",
    "配方来源",
    "其他来源",
    "远古斑点",
    "怪物掉落",
    "处理设备",
    "所需材料",
    "所需原料",
    "季节",
    "地点",
    "位置",
    "时间",
    "天气",
    "配方",
    "材料",
    "解锁条件",
}
SPECIFIC_LABELS = {"生长时间", "成熟时间", "成熟需", "再收获", "再次收获", "再生时间"}
PROCESSING_LABELS = {"制作时间", "加工时间", "加工用时", "处理用时"}


@dataclass
class Node:
    tag: str
    attrs: dict[str, str]
    parent: Node | None = None
    children: list[Node | str] = field(default_factory=list)

    @property
    def classes(self):
        return set(self.attrs.get("class", "").split())

    def descendants(self, tag=None):
        for child in self.children:
            if isinstance(child, Node):
                if tag is None or child.tag == tag:
                    yield child
                yield from child.descendants(tag)


class DocumentParser(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.root = Node("root", {})
        self.stack = [self.root]
        self.nodes = 0

    def handle_starttag(self, tag, attrs):
        self.nodes += 1
        if self.nodes > 150000 or len(self.stack) > 200:
            raise ValueError("HTML complexity limit exceeded")
        node = Node(tag, dict((k, v or "") for k, v in attrs), self.stack[-1])
        self.stack[-1].children.append(node)
        if tag not in VOID:
            self.stack.append(node)

    def handle_startendtag(self, tag, attrs):
        self.handle_starttag(tag, attrs)
        if tag not in VOID:
            self.handle_endtag(tag)

    def handle_endtag(self, tag):
        for index in range(len(self.stack) - 1, 0, -1):
            if self.stack[index].tag == tag:
                del self.stack[index:]
                return

    def handle_data(self, data):
        self.stack[-1].children.append(data)


def tidy(text: str) -> str:
    text = re.sub(r'data-sort-value="[0-9.,+-]+"', "", text)
    return "\n".join(
        line
        for raw in text.replace("\xa0", " ").splitlines()
        if (line := re.sub(r"[ \t\f\v]+", " ", raw).strip())
    )


def ignored(node: Node) -> bool:
    return (
        node.tag in SKIP_TAGS
        or bool(node.classes & SKIP_CLASSES)
        or node.attrs.get("role") == "navigation"
    )


def plain(node: Node | str) -> str:
    if isinstance(node, str):
        return node
    if ignored(node):
        return ""
    if node.tag == "br":
        return "\n"
    if node.tag == "img":
        # Names/quality markers are text, never a downloaded or bundled sprite.
        alt = node.attrs.get("alt", "")
        if (
            node.parent is not None
            and "nametemplate" in node.parent.classes
            and any(c.tag == "a" for c in node.parent.descendants())
        ):
            return ""
        label = re.sub(r"\.(png|gif|jpe?g|webp)$", "", alt, flags=re.IGNORECASE)
        # Drop only known decorative markers, never an unknown item icon.
        if re.fullmatch(r"Marker\d+x\d+", label) or label in {
            "Farming Skill Icon",
            "Mining Skill Icon",
            "Fishing Skill Icon",
            "Foraging Skill Icon",
            "Combat Skill Icon",
            "Blacksmith Icon",
            "Tiller",
            "Artisan",
            "Agriculturist",
            "Cooking Channel",
            "Pierre Icon",
            "Morris Icon",
            "Traveling Cart Icon",
        }:
            return ""
        colored_product = re.fullmatch(
            r"(?:Light Blue|Dark Blue|Light Green|Dark Green|Orange|Yellow|Red|"
            r"Green|Blue|Purple|Pink|Black|White|Brown) "
            r"(Aged Roe|Dried Fruit|Wine|Juice|Jelly|Pickles|Roe)",
            label,
        )
        if colored_product:
            return {
                "Aged Roe": "腌鱼籽",
                "Dried Fruit": "果干",
                "Wine": "果酒",
                "Juice": "果汁",
                "Jelly": "果酱",
                "Pickles": "腌菜",
                "Roe": "鱼籽",
            }[colored_product[1]]
        if label in {"Spring", "Summer", "Fall", "Winter"}:
            return ""
        stage = re.fullmatch(r".+ Stage (\d+)", label)
        if stage:
            return "阶段 " + stage[1]
        return {
            "Gold": "金",
            "HeartIconLarge": "心",
            "Energy": "能量",
            "Health": "生命值",
            "Silver Quality Icon": "银星",
            "Gold Quality Icon": "金星",
            "Iridium Quality Icon": "铱星",
            "Time Icon": "时间",
        }.get(label, label)
    if node.tag == "table":
        return "\n" + table_text(node) + "\n"
    if node.tag == "a":
        visible = "".join(
            plain(c) for c in node.children if not isinstance(c, Node) or c.tag != "img"
        )
        if visible.strip():
            return visible
        if any(c.tag == "img" for c in node.descendants()):
            if node.parent is not None and any(
                isinstance(sibling, Node)
                and sibling is not node
                and sibling.tag == "a"
                and sibling.attrs.get("href") == node.attrs.get("href")
                and any(isinstance(c, str) and c.strip() for c in sibling.children)
                for sibling in node.parent.children
            ):
                return ""
            return node.attrs.get("title", "") or "".join(
                plain(c) for c in node.children
            )
        return ""
    text = "".join(plain(child) for child in node.children)
    if node.tag == "li":
        return "\n• " + text + "\n"
    if node.tag in {"p", "div", "dl", "dd", "dt", "ul", "ol", "tr"}:
        return "\n" + text + "\n"
    return text


def nearest(node: Node, tag: str) -> Node | None:
    parent = node.parent
    while parent is not None:
        if parent.tag == tag:
            return parent
        parent = parent.parent
    return None


def table_text(table: Node) -> str:
    rows = [row for row in table.descendants("tr") if nearest(row, "table") is table]
    if len(rows) > 4096:
        raise ValueError("table row limit exceeded")
    carry: dict[int, tuple[str, int]] = {}
    output = []
    grid = []
    caption = next(
        (c for c in table.children if isinstance(c, Node) and c.tag == "caption"), None
    )
    if caption is not None and (label := tidy(plain(caption))):
        output.append(label)
    for row in rows:
        values = {col: value for col, (value, _) in carry.items()}
        following = {
            col: (value, left - 1) for col, (value, left) in carry.items() if left > 1
        }
        column = 0
        for cell in [
            c for c in row.children if isinstance(c, Node) and c.tag in {"td", "th"}
        ]:
            colspan = int(cell.attrs.get("colspan", "1"))
            rowspan = int(cell.attrs.get("rowspan", "1"))
            if not 1 <= colspan <= 64 or not 1 <= rowspan <= 4096:
                raise ValueError("invalid table span")
            while column in values:
                column += 1
            text = tidy("".join(plain(child) for child in cell.children))
            for offset in range(colspan):
                col = column + offset
                if col in values or col >= 80:
                    raise ValueError("overlapping or oversized table grid")
                values[col] = text
                if rowspan > 1:
                    following[col] = (text, rowspan - 1)
            column += colspan
        carry = following
        if any(values.values()):
            grid.append([values.get(col, "") for col in range(max(values) + 1)])
    # Recipe/item tables quote the game's flavor description in a dedicated
    # column. Keep factual ingredients/quantities, not that third-party prose.
    omitted = set()
    for row in grid[:5]:
        if "名称" in row or "名字" in row:
            omitted.update(
                index
                for index, value in enumerate(row)
                if value in {"图片", "图像", "描述", "游戏描述"}
            )
    for row in grid:
        output.append(
            " | ".join(value for index, value in enumerate(row) if index not in omitted)
        )
    return tidy("\n".join(output))


def extract_document(html: str):
    parser = DocumentParser()
    parser.feed(html)
    containers = [
        n for n in parser.root.descendants() if "mw-parser-output" in n.classes
    ]
    if len(containers) != 1:
        raise ValueError("expected one MediaWiki content root")
    blocks, diagnostics = [], []
    heading, field_name, excluded = "总览", "overview", False
    section_stack = []

    def append(text, kind="text", target=None, title=None):
        text = tidy(text)
        if text:
            blocks.append(
                {
                    "field": target or field_name,
                    "heading": title or heading,
                    "kind": kind,
                    "text": text,
                }
            )

    def infobox(node):
        main_table = next(node.descendants("table"), None)
        group = "信息"
        for row in node.descendants("tr"):
            if nearest(row, "table") is not main_table:
                continue
            cells = [
                c for c in row.children if isinstance(c, Node) and c.tag in {"td", "th"}
            ]
            if len(cells) == 1:
                cell = cells[0]
                if (
                    "infoboxdetail" in cell.classes
                    or cell.attrs.get("id") == "infoboxdetail"
                ):
                    # Only the standalone flavor row; normal value cells use this class too.
                    continue
                if (
                    "infoboxsection" in cell.classes
                    or cell.attrs.get("id") == "infoboxsection"
                ):
                    group = tidy(plain(cell))
                elif "subtable" in cell.classes or any(
                    c.tag == "table" for c in cell.descendants()
                ):
                    text = tidy(plain(cell))
                    target = (
                        "processing"
                        if "制成品" in text or "鱼籽" in text
                        else "overview"
                    )
                    append(text, "table", target, "百科信息框")
                continue
            if len(cells) < 2:
                continue
            label = tidy(plain(cells[0])).rstrip("：:")
            value = tidy("".join(plain(c) for c in cells[1:]))
            target = (
                "processing"
                if group in {"熔炼", "加工"} or label in PROCESSING_LABELS
                else "specific"
                if label in SPECIFIC_LABELS
                else "acquisition"
                if group == "打造" or label in ACQUISITION_LABELS
                else "overview"
            )
            append(label + "：" + value, "infobox", target, "百科信息框：" + group)

    def visit(node):
        nonlocal heading, field_name, excluded
        if "error" in node.classes or "scribunto-error" in node.classes:
            diagnostics.append(
                {
                    "kind": "upstream_render_error",
                    "field": field_name,
                    "heading": heading,
                }
            )
            return
        if ignored(node):
            return
        if "infoboxborder" in node.classes or node.attrs.get("id") == "infoboxborder":
            try:
                infobox(node)
            except (ValueError, RecursionError) as error:
                diagnostics.append(
                    {
                        "kind": "infobox_parse_error",
                        "field": "overview",
                        "message": str(error),
                    }
                )
            return
        if re.fullmatch(r"h[2-6]", node.tag):
            name = tidy(plain(node)).replace("[编辑]", "").strip()
            level = int(node.tag[1])
            while section_stack and section_stack[-1][0] >= level:
                section_stack.pop()
            parent_field = section_stack[-1][2] if section_stack else "specific"
            field_name = (
                "specific"
                if any(entry[1] == "鱼塘" for entry in section_stack)
                else HEADINGS.get(name, parent_field)
            )
            excluded = name in EXCLUDED_HEADINGS or bool(
                section_stack and section_stack[-1][3]
            )
            section_stack.append((level, name, field_name, excluded))
            heading = " / ".join(entry[1] for entry in section_stack)
            return
        if excluded:
            return
        if heading == "作物生长日历" and any(
            n.tag == "script" for n in node.descendants()
        ):
            diagnostics.append(
                {
                    "kind": "script_dependent_section",
                    "field": field_name,
                    "heading": heading,
                }
            )
            return
        if "error" in node.classes or "scribunto-error" in node.classes:
            diagnostics.append(
                {
                    "kind": "upstream_render_error",
                    "field": field_name,
                    "heading": heading,
                }
            )
            return
        if node.tag in {"table", "p", "ul", "ol", "dl"}:
            if any(
                n.classes & {"error", "scribunto-error"} for n in node.descendants()
            ):
                diagnostics.append(
                    {
                        "kind": "upstream_render_error",
                        "field": field_name,
                        "heading": heading,
                    }
                )
            try:
                append(plain(node), "table" if node.tag == "table" else "text")
            except (ValueError, RecursionError) as error:
                diagnostics.append(
                    {
                        "kind": "block_parse_error",
                        "field": field_name,
                        "heading": heading,
                        "message": str(error),
                    }
                )
            return
        for child in node.children:
            if isinstance(child, Node):
                visit(child)

    visit(containers[0])
    return blocks, diagnostics
