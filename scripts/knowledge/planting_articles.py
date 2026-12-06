"""Route existing, source-backed seed and sapling facts into useful columns.

Only pages whose infobox explicitly names a crop are handled. Text and source
references are retained; no planting dates, outcomes or rules are inferred.
"""


def route_planting_details(book):
    moved = 0
    affected = 0
    for item in book["items"].values():
        fields = item["fields"]
        if not any(
            block["kind"] == "infobox" and block["text"].startswith("作物：")
            for field in fields.values()
            for block in field["blocks"]
        ):
            continue
        changed = False
        for name, field in fields.items():
            remaining = []
            for block in field["blocks"]:
                text, heading = block["text"], block["heading"]
                target = name
                if block["kind"] == "infobox":
                    if heading == "百科信息框：购买价格":
                        target = "acquisition"
                    elif text.startswith(
                        (
                            "作物：",
                            "季节：",
                            "成熟需：",
                            "生长时间：",
                            "成熟时间：",
                            "再收获：",
                            "再次收获：",
                            "再生时间：",
                        )
                    ):
                        target = "uses"
                elif heading == "生长阶段":
                    target = "uses"
                elif name == "overview" and heading == "总览":
                    if any(
                        word in text
                        for word in ("不能种", "可以种植", "种植在", "种入", "种在")
                    ):
                        target = "uses"
                    elif any(
                        word in text
                        for word in ("买到", "出售", "获得", "奖励", "提供", "购买")
                    ):
                        target = "acquisition"
                if target == name:
                    remaining.append(block)
                    continue
                destination = fields[target]
                destination["blocks"].append(block)
                for ref in block["sourceRefs"]:
                    if ref not in destination["sourceRefs"]:
                        destination["sourceRefs"].append(ref)
                if destination["state"] == "not_covered":
                    destination["state"] = "value"
                changed = True
                moved += 1
            field["blocks"] = remaining
            if not remaining and field["state"] == "value":
                field["state"] = "not_covered"
        affected += changed
    book["plantingRouting"] = {
        "items": affected,
        "movedIntactBlocks": moved,
        "inferredPlantingRules": False,
    }


def route_common_details(book):
    """Move complete source blocks; never infer a missing relationship."""
    moved = 0
    affected = 0
    for item in book["items"].values():
        fields = item["fields"]
        remaining = []
        changed = False
        for block in fields["overview"]["blocks"]:
            text, heading = block["text"], block["heading"]
            target = None
            if heading == "共用资料范围":
                target = "sources"
            elif heading == "百科信息框：购买价格":
                target = "acquisition"
            elif block["kind"] == "text" and heading == "总览":
                if any(
                    phrase in text
                    for phrase in (
                        "可以在",
                        "可以通过",
                        "也可以通过",
                        "能够通过",
                        "可通过",
                        "能够在",
                    )
                ) and any(
                    word in text for word in ("买到", "购买", "出售", "获得", "找到")
                ):
                    target = "acquisition"
            if target is None:
                remaining.append(block)
                continue
            destination = fields[target]
            destination["blocks"].append(block)
            for ref in block["sourceRefs"]:
                if ref not in destination["sourceRefs"]:
                    destination["sourceRefs"].append(ref)
            if destination["state"] == "not_covered":
                destination["state"] = "value"
            moved += 1
            changed = True
        fields["overview"]["blocks"] = remaining
        if not remaining and fields["overview"]["state"] == "value":
            fields["overview"]["state"] = "not_covered"
        affected += changed
    book["commonRouting"] = {"items": affected, "movedIntactBlocks": moved}
