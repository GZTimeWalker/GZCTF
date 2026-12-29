import { transformerColorizedBrackets } from '@shikijs/colorized-brackets'
import applescript from '@shikijs/langs-precompiled/applescript'
import asm from '@shikijs/langs-precompiled/asm'
import bash from '@shikijs/langs-precompiled/bash'
import cLang from '@shikijs/langs-precompiled/c'
import cpp from '@shikijs/langs-precompiled/cpp'
import csharp from '@shikijs/langs-precompiled/csharp'
import diff from '@shikijs/langs-precompiled/diff'
import docker from '@shikijs/langs-precompiled/docker'
import dockerfile from '@shikijs/langs-precompiled/dockerfile'
import dotenv from '@shikijs/langs-precompiled/dotenv'
import glsl from '@shikijs/langs-precompiled/glsl'
import go from '@shikijs/langs-precompiled/go'
import html from '@shikijs/langs-precompiled/html'
import ini from '@shikijs/langs-precompiled/ini'
import java from '@shikijs/langs-precompiled/java'
import json from '@shikijs/langs-precompiled/json'
import jsonc from '@shikijs/langs-precompiled/jsonc'
import llvm from '@shikijs/langs-precompiled/llvm'
import log from '@shikijs/langs-precompiled/log'
import make from '@shikijs/langs-precompiled/make'
import markdown from '@shikijs/langs-precompiled/markdown'
import powershell from '@shikijs/langs-precompiled/powershell'
import proto from '@shikijs/langs-precompiled/proto'
import python from '@shikijs/langs-precompiled/python'
import rust from '@shikijs/langs-precompiled/rust'
import solidity from '@shikijs/langs-precompiled/solidity'
import sql from '@shikijs/langs-precompiled/sql'
import toml from '@shikijs/langs-precompiled/toml'
import typescript from '@shikijs/langs-precompiled/typescript'
import xml from '@shikijs/langs-precompiled/xml'
import yaml from '@shikijs/langs-precompiled/yaml'
import materialThemeDarker from '@shikijs/themes/material-theme-darker'
import materialThemeLighter from '@shikijs/themes/material-theme-lighter'
import {
  transformerNotationDiff,
  transformerNotationHighlight,
  transformerNotationWordHighlight,
  transformerNotationFocus,
  transformerNotationErrorLevel,
} from '@shikijs/transformers'
import type { MarkedExtension, Token } from 'marked'
import { createHighlighterCoreSync, HighlighterCore } from 'shiki/core'
import { createJavaScriptRegexEngine } from 'shiki/engine/javascript'
import css from '@shikijs/langs-precompiled/css'

let highlighter: HighlighterCore | null = null
let supportedLanguages: string[] | null = null

const initHighlighter = (): HighlighterCore => {
  if (!highlighter) {
    /* prettier-ignore */
    highlighter = createHighlighterCoreSync({
      langs: [
        cLang, cpp, csharp, css, docker, typescript,
        dockerfile, glsl, bash, go, html, ini, java,
        jsonc, json, applescript, asm, diff, dotenv,
        llvm, log, make, proto, solidity, markdown,
        powershell, python, rust, sql, toml, yaml, xml
      ],
      langAlias: {
        "js": "typescript",
        "javascript": "typescript",
        "json": "jsonc"
      },
      themes: [materialThemeDarker, materialThemeLighter],
      engine: createJavaScriptRegexEngine(),
    })
    supportedLanguages = highlighter.getLoadedLanguages()
    supportedLanguages.push('text', 'plain', 'ansi')
  }

  return highlighter
}

const transformers = [
  transformerNotationDiff(),
  transformerNotationHighlight(),
  transformerNotationWordHighlight(),
  transformerNotationFocus(),
  transformerNotationErrorLevel(),
  transformerColorizedBrackets(),
]

const highlightCache = new Map<string, Map<string, { html: string; size: number }>>()
const highlightCacheOrder: { lang: string; code: string }[] = []
let highlightCacheChars = 0
const MAX_HIGHLIGHT_CACHE_ENTRIES = 256
const MAX_HIGHLIGHT_CACHE_CHARS = 2 * 1024 * 1024

const highlight = (code: string, lang: string) => {
  const highlighter = initHighlighter()

  if (supportedLanguages && !supportedLanguages.includes(lang)) {
    lang = 'text'
  }

  const langCache = highlightCache.get(lang)
  const cached = langCache?.get(code)
  if (cached !== undefined) return cached.html

  const html = highlighter.codeToHtml(code, {
    lang,
    themes: { dark: 'material-theme-darker', light: 'material-theme-lighter' },
    cssVariablePrefix: '--code-',
    defaultColor: 'light-dark()',
    transformers,
  })

  const entrySize = code.length + html.length
  if (entrySize <= MAX_HIGHLIGHT_CACHE_CHARS) {
    const cache = langCache ?? new Map<string, { html: string; size: number }>()
    if (!langCache) highlightCache.set(lang, cache)
    cache.set(code, { html, size: entrySize })
    highlightCacheOrder.push({ lang, code })
    highlightCacheChars += entrySize
    while (
      highlightCacheOrder.length > MAX_HIGHLIGHT_CACHE_ENTRIES ||
      highlightCacheChars > MAX_HIGHLIGHT_CACHE_CHARS
    ) {
      const oldest = highlightCacheOrder.shift()
      if (!oldest) break
      const oldestCache = highlightCache.get(oldest.lang)
      const entry = oldestCache?.get(oldest.code)
      if (!oldestCache || !entry) continue
      oldestCache.delete(oldest.code)
      highlightCacheChars -= entry.size
      if (oldestCache.size === 0) highlightCache.delete(oldest.lang)
    }
  }

  return html
}

export function ShikiExtension(): MarkedExtension {
  return {
    walkTokens: (token: Token) => {
      if (token.type !== 'code') return

      const { lang = 'text', text } = token
      Object.assign(token, { type: 'html', block: true, text: highlight(text, lang) })
    },
  }
}
