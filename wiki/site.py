"""Render independent, project-relative HTML pages. JS enhances search and filtering."""
import json
import re
from html import escape, unescape
from types import SimpleNamespace

from Tools.check_art import ACTORS
from . import entries

TOPICS = {
    "items": ("Items & crafting", "cache.jpg", "Materials, tools and gear"),
    "creatures": ("Creatures", "hunter.jpg", "Behavior, taming and riding"),
    "building": ("Building", "lodge.jpg", "Structures and timber costs"),
    "guides": ("Survival guides", "ranger.jpg", "From first steps to field rescue"),
}
NAV = {"index": "Home", "items": "Items", "creatures": "Creatures", "building": "Building", "guides": "Guides"}
ICONS = {
    "search": '<circle cx="10.5" cy="10.5" r="7"/><path d="m16 16 5 5"/>',
    "arrow": '<path d="M3 12h17m-7-7 7 7-7 7"/>',
    "chevron": '<path d="m9 6 6 6-6 6"/>',
    "book": '<path d="M12 6C10 4 5 4 2 5v14c3-1 8-1 10 1 2-2 7-2 10-1V5c-3-1-8-1-10 1v14"/>',
    "hammer": '<path d="m7 5 4-3 9 9-3 3-4-4-9 11-2-2L12 9 9 6 5 7Z"/>',
    "compass": '<circle cx="12" cy="12" r="9"/><path d="m16 8-2.6 5.4L8 16l2.6-5.4Z"/>',
    "external": '<path d="M7 17 18 6M8 6h10v10"/>',
}
EXTRA_KEYS = [
    ("Tab / C", "Inventory / crafting"), ("F", "Open a chest or tame pack"),
    ("Mouse wheel", "Cycle through filled hotbar slots on foot"),
    ("T / Shift + T", "Move stack / move one"), ("T in Explore", "Load or unload timber"),
    ("H / H then J", "Controls / field notes"), ("Esc / F5", "Menu / save"),
    ("H then Tab", "World and co-op"), ("F2", "Performance overlay"),
    ("N / H then P", "Classic bearing / solo practice"),
]


def icon(name):
    return (f'<svg class="symbol" viewBox="0 0 24 24" fill="none" stroke="currentColor" '
            f'stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">{ICONS[name]}</svg>')


def img(file, alt="", cls="", lazy=False):
    load = ' loading="lazy"' if lazy else ""
    return f'<img class="{cls}" src="assets/{file}" alt="{escape(alt)}"{load}>'


def heading(name, symbol, more=""):
    return f'<div class="heading"><h2>{icon(symbol)}{escape(name)}</h2><i></i>{more}</div>'


def search():
    return f'''<search hidden>
        {icon("search")}<input type="search" aria-label="Search the wiki" placeholder="Search items, creatures, guides…"
            autocomplete="off" spellcheck="false" aria-controls="results" aria-keyshortcuts="/">
        <kbd>/</kbd><div id="results" hidden></div><span class="sr" role="status"></span>
    </search>'''


class Wiki:
    def __init__(self, data, development=False):
        self.tag = "v" + data["version"]
        self.label = ("Dev · " if development else "") + self.tag
        self.f = f = SimpleNamespace(**data["facts"])
        self.controls = data["controls"] + EXTRA_KEYS
        self.controls.append((f.flightKey, "Solo debug flight · Take off on foot or land on clear ground"))
        self.items, self.pieces = data["items"], data["pieces"]
        self.notes = entries.items(f)
        self.build_notes = entries.buildings(f, self.pieces)
        self.creatures = entries.creatures(f)
        self.guides = entries.guides(f, self.pieces, self.items)
        self.records = {}
        self.links = {key: key+".html" for key in NAV}
        self.names = dict(NAV)
        self.check_coverage()
        for key, item in self.items.items():
            self.register(key, "items", item["name"], key+".svg", item["use"])
        for key, creature in self.creatures.items():
            self.register(key, "creatures", creature["name"], creature["image"], creature["use"])
        for key, piece in self.pieces.items():
            self.register(key, "building", piece["name"], key+".svg", piece["use"])
        for key, (name, scene, use, _) in self.guides.items():
            self.register(key, "guides", name, scene, use)

    def check_coverage(self):
        actors = {entry["actor"] for entry in self.creatures.values()} | {"Traveler"}
        if actors != ACTORS.keys():
            raise ValueError(f"Check wiki coverage for actors {actors ^ ACTORS.keys()}")
        for name, game, wiki in (("item", self.items, self.notes), ("piece", self.pieces, self.build_notes)):
            if game.keys() != wiki.keys():
                raise ValueError(f"Update {name} notes for {game.keys() ^ wiki.keys()}")
        for key, item in self.items.items():
            if not item["use"] or not item["name"]:
                raise ValueError(f"Missing game description for {key}")
            if item["cost"] is not None:
                if not item["cost"] or not item["shortcut"]:
                    raise ValueError(f"Incomplete recipe for {key}")
                for ingredient, n in item["cost"].items():
                    if ingredient not in self.items or n < 1:
                        raise ValueError(f"Invalid {ingredient} cost for {key}")
            elif item["yield"] < 1:
                raise ValueError(f"Missing yield for {key}")

    def register(self, key, group, name, image, use):
        url = re.sub(r"[^a-z0-9]+", "-", name.lower()).strip("-") + ".html"
        if key in self.links or url in self.links.values():
            raise ValueError(f"Duplicate wiki page {key} / {url}")
        self.links[key], self.names[key] = url, name
        self.records[key] = dict(name=name, group=group, image=image, use=use, url=url)

    def link(self, key, label=None, cls=""):
        return f'<a class="{cls}" href="{self.links[key]}">{label or escape(self.names[key])}</a>'

    def text(self, text):
        safe = re.sub(r"`([^`]+)`", r"<kbd>\1</kbd>", escape(text))
        return re.sub(r"\[(\w+)\]", lambda m: self.link(m[1]), safe)

    def section(self, title, body):
        return f'<section><h2>{escape(title)}</h2><p>{self.text(body)}</p></section>'

    def more(self, key, label):
        return self.link(key, label + icon("arrow"), "more")

    def page(self, key, body):
        group = self.records[key]["group"] if key in self.records else key
        def nav(k):
            active = ' aria-current="page"' if k == group else ""
            return f'<a href="{self.links[k]}"{active}>{NAV[k]}</a>'
        title = "Fernshore Wiki" if key == "index" else escape(self.names[key]) + " · Fernshore Wiki"
        trail = ""
        if key != "index":
            parent = self.link(group) + icon("chevron") if key != group else ""
            trail = f'''<div class="trail wrap"><div>{self.link("index")}{icon("chevron")}{parent}
                <span>{escape(self.names[key])}</span></div>{search()}</div>'''
        return f'''<!doctype html>
<html lang="en"><head>
<meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{title}</title>
<link rel="icon" href="assets/Crest.svg"><link rel="stylesheet" href="assets/wiki.css">
<script defer src="assets/catalog.js"></script><script defer src="assets/wiki.js"></script>
</head><body>
<a href="#content" class="sr skip">Skip to content</a>
<header><div class="wrap mast">
<a class="brand" href="index.html">{img("Crest.svg")}Fernshore</a>
<nav aria-label="Main">{''.join(nav(k) for k in NAV)}</nav>
<a class="version" href="https://github.com/jellison/fernshore/releases" title="Fernshore releases">
<span></span>{self.label}{icon("external")}</a>
</div></header>
<main id="content">{trail}{body}</main>
<footer class="wrap">{img("Crest.svg")}<span>Fernshore Wiki · {self.label}</span>
<a href="https://github.com/jellison/fernshore">GitHub {icon("external")}</a>
<a href="#content">Back to top ↑</a></footer>
</body></html>'''

    def badge(self, key, count=None):
        record = self.records[key]
        quantity = f'<b>{count} × </b>' if count else ""
        return self.link(key, img(record["image"]) + quantity + escape(record["name"]), "badge")

    def ingredients(self, cost):
        return '<div class="ingredients">' + "".join(self.badge(k,n) for k,n in cost.items()) + '</div>'

    def guide_row(self, key):
        row = self.records[key]
        return self.link(key, img(row["image"],lazy=True) + f'<span>{escape(row["name"])}</span>' + icon("chevron"), "row")

    def recipes(self):
        rows = []
        for key, item in sorted(self.items.items(), key=lambda pair: pair[1]["shortcut"]):
            if item["cost"]:
                rows.append(f'<tr><th scope="row">{self.badge(key)}</th><td>{self.ingredients(item["cost"])}</td>'
                            f'<td><kbd>C</kbd> <kbd>{item["shortcut"]}</kbd></td></tr>')
        return f'''<table class="recipes"><thead><tr><th>Crafted item</th><th>Materials</th>
            <th>Keys</th></tr></thead><tbody>{"".join(rows)}</tbody></table>'''

    def home(self):
        cards = []
        for key, (name, scene, _) in TOPICS.items():
            count = sum(record["group"] == key for record in self.records.values())
            cards.append(self.link(key, f'''{img(scene)}<div><h3>{escape(name)}</h3>
                <span>{count} entries</span>{icon("arrow")}</div>''', "topic " + key))
        return f'''<div class="hero">
            <div class="wrap">
                <div class="eyebrow">Wilderness field guide</div>
                <h1>Fernshore Wiki</h1>
                <p>Find crafting recipes, tame dinosaurs and build your camp.</p>
                {search()}
            </div>
        </div>
        <div class="wrap home">
            {heading("Explore the wiki", "compass")}
            <div class="topics">{"".join(cards)}</div>
            <div class="columns">
              <section>{heading("Crafting recipes","hammer", self.more("items","All items"))}{self.recipes()}</section>
              <section>{heading("Field guides","book",self.more("guides","All guides"))}
                <div class="panel">{"".join(self.guide_row(key) for key in ("start","hauling","storehouse","rescue"))}</div>
              </section>
            </div>
        </div>'''

    def listing(self, group):
        name, _, desc = TOPICS[group]
        cards = []
        filters = ""
        if group == "items":
            kinds = ["All", "Craftable", *sorted({kind for kind, _ in self.notes.values()})]
            filters = '<div class="filters" hidden>' + "".join(
                f'<button aria-pressed="{str(kind=="All").lower()}">{kind}</button>' for kind in kinds) + "</div>"
        for key, entry in sorted(self.records.items(), key=lambda pair: pair[1]["name"]):
            if entry["group"] != group:
                continue
            tags = ""
            title = f'<h2>{escape(entry["name"])}</h2>'
            if group == "items":
                item = self.items[key]
                kind = self.notes[key][0]
                tags = kind + (" Craftable" if item["cost"] else "")
                label = kind + " · " + item["weight"]
                picture = img(entry["image"])
            elif group == "building":
                label = f'{self.pieces[key]["cost"]} timber'
                picture = img(key+".webp")
            elif group == "creatures":
                label = self.creatures[key]["stats"]["Temperament"]
                picture = img(entry["image"])
            else:
                label = ""
                picture = img(entry["image"])
            tag = f'<small>{label}</small>' if label else ""
            cards.append(f'''<a href="{entry["url"]}" class="card" data-tags="{tags}">
                <div class="visual">{picture}</div><div>{tag}{title}
                <p>{escape(entry["use"])}</p></div>{icon("chevron")}</a>''')
        return f'''<div class="wrap directory"><h1>{escape(name)}</h1><p>{desc}</p>{filters}
            <div class="grid {group}">{"".join(cards)}</div></div>'''

    def detail(self, key):
        entry = self.records[key]
        group = entry["group"]
        name = escape(entry["name"])
        extra = ""
        if group == "items":
            item = self.items[key]
            kind, note = self.notes[key]
            image = key+".webp" if key != "dart" else entry["image"]
            stats = {"Weight": item["weight"], "Hotbar": "Yes" if item["hotbar"] else "No"}
            body = ""
            if item["cost"]:
                stats["Craft"] = f'`C` then `{item["shortcut"]}`'
                body += f'''<section><h2>Crafting recipe</h2>{self.ingredients(item["cost"])}
                    <p>Discover each material, then craft from your bag and chests within {self.f.StorageReach} m.
                    {self.link("storage","How crafting works")}</p></section>'''
            else:
                stats["Yield"] = str(item["yield"]) + (" per standard hit" if key=="timber" else " per patch")
                stats["Gather"] = "[axe]" if key=="timber" else "`E`"
                if key != "timber":
                    stats["Regrowth"] = f"{self.f.Regrow} seconds"
            body += self.section("How to use" if item["cost"] else "Where to find it", note)
            uses = {k:v["cost"][key] for k,v in self.items.items() if key in (v["cost"] or {})}
            if key == "timber":
                uses.update({k:v["cost"] for k,v in self.pieces.items()})
            if uses:
                body += '<section><h2>Used in</h2><div class="uses">' + "".join(
                    self.link(k, img(self.records[k]["image"]) + f'<span>{escape(self.names[k])}</span>'
                              f'<small>{n} × {name}</small>' + icon("chevron"), "row") for k,n in uses.items()) + '</div></section>'
        elif group == "building":
            piece = self.pieces[key]
            kind, image = "Building", key+".webp"
            stats = {"Hammer menu": f'`{piece["shortcut"]}`', "Width": f'{piece["width"]} m'}
            if piece["gap"]:
                stats["Open gap"] = f'{piece["gap"]} m'
            body = f'''<section><h2>Construction cost</h2>{self.ingredients({"timber":piece["cost"]})}
                <p>Equip the {self.link("hammer")}, right-click and press <kbd>{piece["shortcut"]}</kbd>.
                Rotate with <kbd>R</kbd> and left-click to place.</p></section>'''
            body += self.section("Placement and use",self.build_notes[key])
            body += self.section("Salvage","Select Salvage with the hammer to recover all timber. See [storehouse].")
        elif group == "creatures":
            creature = self.creatures[key]
            kind, image, stats = "Creature", entry["image"], creature["stats"]
            body = "".join(self.section(*section) for section in creature["sections"])
            if key == "parasaur":
                extra += '<h3>Coats</h3><p>Every animal has its own name and one of these coats.</p><div class="coats">' + "".join(
                    f'<figure>{img(f"coat{i}.webp",animal)}<figcaption>{escape(animal)}</figcaption></figure>'
                    for i, animal in enumerate(self.f.Names)) + '</div>'
            extra += img(creature["scene"], entry["name"]+" in the woodland", "photo", True)
        else:
            kind, image, stats = "Survival guide", entry["image"], {}
            body = "".join(self.section(*section) for section in self.guides[key][3])
            if key == "controls":
                body += '<table class="controls">' + "".join(
                    f'<tr><th scope="row">{escape(key)}</th><td>{escape(use)}</td></tr>' for key,use in self.controls) + '</table>'
            extra = '<h3>More guides</h3>' + "".join(self.guide_row(k) for k in self.guides if k != key)
        visual = "photo" if group == "guides" else "model"
        facts = "".join(f'<div><dt>{k}</dt><dd>{self.text(v)}</dd></div>' for k,v in stats.items())
        table = f'<dl>{facts}</dl>' if facts else ""
        return f'''<article class="wrap detail">
            <div class="intro"><div class="eyebrow">{kind}</div><h1>{name}</h1><p>{escape(entry["use"])}</p></div>
            <aside><div class="panel">{img(image,entry["name"],visual)}{table}</div>
            <div class="extras">{extra}</div></aside><div class="prose">{body}</div>
        </article>'''

    def render(self, out):
        pages = {"index":self.home(), **{group:self.listing(group) for group in TOPICS}}
        for key, record in self.records.items():
            pages[key] = self.detail(key)
            # Include article text and ingredient names in the full-text index.
            # Sidebars also link to unrelated guides. Keep those titles out of the index.
            article = pages[key]
            if record["group"] == "guides":
                article = re.sub(r'<div class="extras">.*?</aside>', '', article, flags=re.S)
            words = re.sub(r"<[^>]*>", " ", article)
            record["text"] = " ".join(unescape(words).split())
        for key, body in pages.items():
            (out/self.links[key]).write_text(self.page(key,body),encoding="utf-8")
        catalog = json.dumps(list(self.records.values()),ensure_ascii=False)
        (out/"assets/catalog.js").write_text("const catalog = " + catalog + ";\n",encoding="utf-8")
