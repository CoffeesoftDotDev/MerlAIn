"""Sphinx configuration for the MerlAIn documentation site."""

from __future__ import annotations

import posixpath
import re
from pathlib import Path

DOCS_DIR = Path(__file__).resolve().parent
REPO_URL = "https://github.com/CoffeesoftDotDev/MerlAIn"
RAW_URL = "https://raw.githubusercontent.com/CoffeesoftDotDev/MerlAIn/main"

project = "MerlAIn"
author = "MerlAIn contributors"
copyright = "2026, MerlAIn contributors"
language = "en"

extensions = [
    "myst_parser",
    "sphinx_copybutton",
    "sphinx_design",
    "sphinxcontrib.mermaid",
]
source_suffix = {".md": "markdown"}
exclude_patterns = ["_build"]

myst_enable_extensions = ["alert", "colon_fence"]
myst_fence_as_directive = ["mermaid"]
myst_heading_anchors = 3
# Older records contain HTTP and JSONC samples that Pygments cannot lex; they are kept unchanged.
suppress_warnings = ["misc.highlighting_failure"]

html_theme = "furo"
html_title = "MerlAIn documentation"
html_logo = "_static/logo.png"
html_favicon = "_static/favicon.ico"
html_static_path = ["_static"]
html_css_files = ["custom.css"]
# The OpenAPI contract is published with the site, at openapi/, and rendered by api-reference.html.
html_extra_path = ["../contracts"]
templates_path = ["_templates"]
html_additional_pages = {"api-reference": "api-reference.html"}
html_theme_options = {
    "navigation_with_keys": True,
    # A literal URL, so tools that read conf.py without running it can see the edit links.
    "source_repository": "https://github.com/CoffeesoftDotDev/MerlAIn/",
    "source_branch": "main",
    "source_directory": "docs/",
    # Gold accent of the app, darkened in the light theme for contrast.
    "light_css_variables": {
        "color-brand-primary": "#855300",
        "color-brand-content": "#6b4300",
    },
    "dark_css_variables": {
        "color-brand-primary": "#e9b55c",
        "color-brand-content": "#f5c979",
    },
}

copybutton_prompt_text = r">>> |\.\.\. |\$ |PS> "
copybutton_prompt_is_regexp = True

_LINK = re.compile(r"(!?)(\[[^\]\n]*\])\(([^)\s#]+)(#[^)\s]*)?\)")


def _to_repository_url(docname: str, match: re.Match[str]) -> str:
    image, label, target, anchor = match.groups()
    if "://" in target or target.startswith(("mailto:", "/")):
        return match.group(0)
    path = posixpath.normpath(posixpath.join("docs", posixpath.dirname(docname), target))
    local = DOCS_DIR.parent / path
    if path.startswith("docs/") and not local.is_dir():
        return match.group(0)
    if image:
        url = f"{RAW_URL}/{path}"
    else:
        kind = "tree" if local.is_dir() else "blob"
        url = f"{REPO_URL}/{kind}/main/{path}"
    return f"{image}{label}({url}{anchor or ''})"


def _link_outside_docs(app, docname: str, source: list[str]) -> None:
    """Points links that leave docs/ (or target a folder) to GitHub, keeping sources unchanged."""
    source[0] = _LINK.sub(lambda match: _to_repository_url(docname, match), source[0])


def setup(app):
    app.connect("source-read", _link_outside_docs)
    return {"parallel_read_safe": True, "parallel_write_safe": True}
