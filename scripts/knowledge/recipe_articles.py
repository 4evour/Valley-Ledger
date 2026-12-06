"""Link explicit shared crafting/cooking rows to products and ingredients.

Only named page links with an exact catalog name are bound. Category ingredients,
merged rows and ambiguous outputs remain unresolved, never expanded or guessed.
Original quantities, unlock conditions, row notes and source footnotes travel
with every accepted recipe. Flavor descriptions and images are not copied.
"""

from __future__ import annotations

from collection_articles import append_block, ordered_nodes
from table_data import expanded_rows
from item_identity import normalized_name
from machine_articles import LINKED_PAGE, source_page_items
from wiki_document import DocumentParser, extract_document, plain, tidy

RECIPE_PAGES = {"打造", "烹饪"}
OMIT_COLUMNS = {"图片", "图像", "圖案", "描述", "游戏描述"}


def exact_linked_items(cell, by_page, names):
    found = set()
    for link in cell.descendants("a"):
        match = LINKED_PAGE.search(link.attrs.get("href", ""))
        if not match:
            continue
        label = normalized_name(tidy(plain(link)))
        candidates = {
            item_id
            for item_id in by_page.get(match[1], set())
            if normalized_name(names[item_id]) == label
        }
        if len(candidates) == 1:
            found.update(candidates)
    return found


def cited_notes(nodes, references):
    ids = []
    for node in nodes:
        for sup in node.descendants("sup"):
            if "reference" not in sup.classes:
                continue
            for link in sup.descendants("a"):
                target = link.attrs.get("href", "").split("#")[-1]
                if target not in references:
                    return None
                if target not in ids:
                    ids.append(target)
    return "\n".join(references[key] for key in ids)


def recipe_rows(parser):
    roots = [n for n in parser.root.descendants() if "mw-parser-output" in n.classes]
    if len(roots) != 1:
        raise ValueError("Recipe page has no unique content root")
    references = {
        n.attrs["id"]: tidy(plain(n))
        for n in roots[0].descendants("li")
        if n.attrs.get("id", "").startswith("cite_note")
    }
    for table in ordered_nodes(roots[0]):
        if table.tag != "table":
            continue
        rows = list(expanded_rows(table))
        if not rows or rows[0] is None:
            continue
        headers = [tidy(plain(c)) for c in rows[0]]
        ingredient = next((h for h in ("材料", "所需原料") if h in headers), None)
        unlock = next((h for h in ("配方来源", "食谱来源") if h in headers), None)
        if ingredient is None or unlock is None or "名称" not in headers:
            continue
        for cells in rows[1:]:
            if cells is None or len(cells) != len(headers):
                yield None
                continue
            notes = cited_notes(rows[0] + cells, references)
            if notes is None:
                yield None
                continue
            text = "\n".join(
                f"{header}：{tidy(plain(cell))}"
                for header, cell in zip(headers, cells)
                if header not in OMIT_COLUMNS and tidy(plain(cell))
            )
            signature = " | ".join(
                tidy(plain(cell))
                for header, cell in zip(headers, cells)
                if header not in OMIT_COLUMNS
            )
            if notes:
                text += "\n原文参考与注释：\n" + notes
            yield (
                cells[headers.index("名称")],
                cells[headers.index(ingredient)],
                text,
                signature,
            )


def generic_recipe_inputs(product_id, cell, game_data):
    """Expand named generic cooking ingredients only when native recipe agrees."""
    text = tidy(plain(cell))
    categories = set()
    for raw in game_data.get("cookingrecipes", {}).values():
        parts = raw.split("/")
        if len(parts) < 3 or "(O)" + parts[2].split()[0] != product_id:
            continue
        ingredients = parts[0].split()
        for value in ingredients[::2]:
            if value in {"-4", "-5", "-6"}:
                categories.add(int(value))
    words = {-4: "鱼", -5: "蛋", -6: "奶"}
    return {
        "(O)" + item_id
        for item_id, data in game_data.get("objects", {}).items()
        if data["Category"] in categories and words[data["Category"]] in text
    }


def add_recipe_relations(book, snapshot, index, source_metadata, game_data=None):
    game_data = game_data or {}
    by_page = source_page_items(book)
    names = {i: item["name"] for i, item in book["items"].items()}
    used_inputs, used_outputs = set(), set()
    accepted, skipped, added_uses, duplicate_uses = 0, 0, 0, 0
    generic_links = 0
    for page in index:
        if page["title"] not in RECIPE_PAGES:
            continue
        raw = (snapshot / "content/zh/pages" / f"{page['id']}.html").read_bytes()
        parser = DocumentParser()
        parser.feed(raw.decode("utf-8"))
        source_id, source = source_metadata(page, raw, parser)
        if source["title"] != page["title"]:
            raise ValueError("Canonical recipe page changed")
        blocks, warnings = extract_document(raw.decode("utf-8"))
        if warnings:
            book["diagnostics"].append(
                {"kind": "recipe_relation_upstream_errors", "pageId": page["id"]}
            )
            continue
        for row_index, row in enumerate(recipe_rows(parser), 1):
            if row is None:
                skipped += 1
                book["diagnostics"].append(
                    {
                        "kind": "recipe_row_shape_or_reference_unresolved",
                        "pageId": page["id"],
                        "recipeRow": row_index,
                    }
                )
                continue
            output_cell, ingredient_cell, text, signature = row
            products = exact_linked_items(output_cell, by_page, names)
            if len(products) != 1:
                skipped += 1
                book["diagnostics"].append(
                    {
                        "kind": "recipe_output_identity_unresolved",
                        "pageId": page["id"],
                        "recipeRow": row_index,
                        "output": tidy(plain(output_cell)),
                    }
                )
                continue
            product_id = next(iter(products))
            # A crafted output must be a single known game item, not a furniture
            # variant or generic category whose name merely appears in a row.
            if not product_id.startswith(("(O)", "(BC)", "(W)", "(T)", "(TR)")):
                continue
            ingredients = exact_linked_items(ingredient_cell, by_page, names)
            generic = (
                generic_recipe_inputs(product_id, ingredient_cell, game_data)
                & book["items"].keys()
            )
            ingredients |= generic
            generic_links += len(generic)
            heading = f"{page['title']}配方 / {names[product_id]}"
            book["sources"][source_id] = source
            append_block(
                book["items"][product_id]["fields"],
                "acquisition",
                text,
                heading,
                source_id,
                "table",
            )
            used_outputs.add(product_id)
            for ingredient_id in sorted(ingredients - products):
                if any(
                    signature in block["text"]
                    for block in book["items"][ingredient_id]["fields"]["uses"][
                        "blocks"
                    ]
                ):
                    duplicate_uses += 1
                    continue
                added_uses += 1
                append_block(
                    book["items"][ingredient_id]["fields"],
                    "uses",
                    text,
                    heading,
                    source_id,
                    "table",
                )
                used_inputs.add(ingredient_id)
            accepted += 1
    book["recipeCompilation"] = {
        "method": "shared_recipe_rows_with_exact_named_page_links",
        "acceptedRows": accepted,
        "skippedRows": skipped,
        "ingredientItems": len(used_inputs),
        "addedIngredientRecipeBlocks": added_uses,
        "existingIngredientRecipesRetainedWithoutDuplication": duplicate_uses,
        "productItems": len(used_outputs),
        "categoryExpansion": bool(generic_links),
        "genericIngredientLinks": generic_links,
        "genericScope": "named_fish_egg_milk_categories_confirmed_by_installed_cooking_recipe",
        "inferredOutputCounts": False,
        "originalConditionsPreserved": True,
    }


def route_weapon_details(book):
    """Place intact weapon introduction paragraphs beside their actual purpose."""
    moved = 0
    for item_id, item in book["items"].items():
        if not item_id.startswith("(W)"):
            continue
        fields = item["fields"]
        remaining = []
        for block in fields["overview"]["blocks"]:
            text = block["text"]
            target = None
            if block["kind"] == "text" and block["heading"] == "总览":
                if "锻造" in text and any(w in text for w in ("结合", "合成", "花费")):
                    target = "processing"
                elif any(w in text for w in ("获得", "获取", "购买")):
                    target = "acquisition"
            if target is None:
                remaining.append(block)
                continue
            fields[target]["blocks"].append(block)
            for ref in block["sourceRefs"]:
                if ref not in fields[target]["sourceRefs"]:
                    fields[target]["sourceRefs"].append(ref)
            if fields[target]["state"] == "not_covered":
                fields[target]["state"] = "value"
            moved += 1
        fields["overview"]["blocks"] = remaining
        if not remaining and fields["overview"]["state"] == "value":
            fields["overview"]["state"] = "not_covered"
    book["weaponRouting"] = {"movedIntactBlocks": moved}
