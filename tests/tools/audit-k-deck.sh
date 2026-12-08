#!/usr/bin/env bash
# K design-token audit (Phase 7). Reports raw color literals, legacy tokens, off-system type and
# leftover theme code. Exits 1 on any finding, 2 if grep itself errors, 0 and "audit: clean" otherwise.
#
# Usage: bash tests/tools/audit-k-deck.sh [path ...]
#   default paths: frontend/src/app frontend/src/styles.scss frontend/src/index.html
#
# Audits (07-RESEARCH.md "Audit commands"):
#   A1  raw color literals            (skips the :root block in styles.scss, lines with CHART_PALETTE,
#                                      and index.html / favicon.svg)
#   A2  legacy tokens                 (a custom property name must end at the token: --bg-app is not --bg)
#   A3  gradients / Inter / dotPulse
#   A4  font-weight 500 / 700 / 900
#   A5  font-size under 14px          (skips lines carrying "tab-label-exception" in app.component.scss)
#   A5b font-size in rem or em
#   A6  theme leftovers
#   A7  min-width / min-height under 44px in px (touch-target rule; size text measures in ch)
set -u

if [ "$#" -gt 0 ]; then
  PATHS=("$@")
else
  PATHS=(frontend/src/app frontend/src/styles.scss frontend/src/index.html)
fi

INCLUDES=(--include='*.scss' --include='*.html' --include='*.ts')
FOUND=0

# First :root block in a styles.scss: from the line starting ":root {" to the first line that is exactly "}".
root_range() {
  awk '
    { sub(/\r$/, "") }
    !s && /^:root \{/ { s = NR }
    s && !e && /^\}$/ { e = NR; print s " " e; exit }
  ' "$1"
}

# run_audit <id> <grep-pattern>   (PCRE, recursive, with include globs)
run_audit() {
  local id="$1" pattern="$2" out rc line file lineno text base rr rs re
  out=$(grep -rnHP "${INCLUDES[@]}" -e "$pattern" "${PATHS[@]}" 2>&1)
  rc=$?
  if [ "$rc" -gt 1 ]; then
    echo "audit: grep failed for $id (exit $rc)" >&2
    echo "$out" >&2
    exit 2
  fi
  [ "$rc" -eq 1 ] && return 0

  while IFS= read -r line; do
    [ -z "$line" ] && continue
    if [[ "$line" =~ ^(([A-Za-z]:)?[^:]*):([0-9]+):(.*)$ ]]; then
      file="${BASH_REMATCH[1]}"
      lineno="${BASH_REMATCH[3]}"
      text="${BASH_REMATCH[4]}"
    else
      file=""; lineno=0; text="$line"
    fi
    base="${file##*/}"

    if [ "$id" = "A1" ]; then
      [ "$base" = "index.html" ] && continue
      [ "$base" = "favicon.svg" ] && continue
      case "$text" in *CHART_PALETTE*) continue ;; esac
      if [ "$base" = "styles.scss" ]; then
        rr=$(root_range "$file")
        if [ -n "$rr" ]; then
          rs="${rr% *}"; re="${rr#* }"
          if [ "$lineno" -ge "$rs" ] && [ "$lineno" -le "$re" ]; then continue; fi
        fi
      fi
    fi

    if [ "$id" = "A5" ] && [ "$base" = "app.component.scss" ]; then
      case "$text" in *tab-label-exception*) continue ;; esac
    fi

    echo "[$id] $file:$lineno: $text"
    FOUND=$((FOUND + 1))
  done <<< "$out"
}

# A1: the (?<!&) lookbehind skips HTML entities such as &#8250;
run_audit A1 '(?<!&)#[0-9a-fA-F]{3,8}\b|\b(rgba?|hsla?)\('
# A2: (?![\w-]) instead of \b so that --bg-app is not mistaken for the legacy --bg
run_audit A2 'var\(--(bg|bg-alt|surface|text-primary|text-secondary|nav-bg|nav-bg-top|card-shadow|card-shadow-hover|gradient[a-z-]*|accent-green|error|success|font-family|color-accent|table-header-bg|hover-bg)(?![\w-])'
run_audit A3 '\bgradient|dotPulse|gradientFlow|gradientShift|font-family: *.?Inter'
run_audit A4 'font-weight: *(500|700|900)'
run_audit A5 'font-size: *(1[0-3]|[0-9])(\.\d+)?px'
run_audit A5b 'font-size: *[0-9.]+(rem|em)\b'
run_audit A6 'theme-toggle|mobile-theme|ThemeService|sentimentPalette'
run_audit A7 'min-(width|height): *([0-9]|[1-3][0-9]|4[0-3])(\.[0-9]+)?px\b'

if [ "$FOUND" -gt 0 ]; then
  echo "audit: $FOUND finding(s)"
  exit 1
fi
echo "audit: clean"
exit 0
