import { Skeleton, Text, TextProps, Typography } from '@mantine/core'
import 'katex/dist/katex.min.css'
import { Marked } from 'marked'
import { forwardRef, useMemo, Suspense, FC } from 'react'
import { KatexExtension } from '@Utils/marked/KatexExtension'
import { ShikiExtension } from '@Utils/marked/ShikiExtension'
import classes from '@Styles/Typography.module.css'

const MAX_RENDER_CACHE_ENTRIES = 64

const markdownCache = new Map<string, string>()
const inlineMarkdownCache = new Map<string, string>()

const readCache = (cache: Map<string, string>, key: string) => {
  const value = cache.get(key)
  if (value === undefined) return undefined
  cache.delete(key)
  cache.set(key, value)
  return value
}

const writeCache = (cache: Map<string, string>, key: string, value: string) => {
  cache.delete(key)
  cache.set(key, value)
  if (cache.size > MAX_RENDER_CACHE_ENTRIES) {
    const oldest = cache.keys().next().value
    if (oldest !== undefined) cache.delete(oldest)
  }
}

const markdownParser = new Marked().use(KatexExtension()).use(ShikiExtension()).setOptions({ silent: true })
const inlineMarkdownParser = new Marked().use(KatexExtension()).setOptions({ silent: true })

const renderMarkdown = (source: string) => {
  const cached = readCache(markdownCache, source)
  if (cached !== undefined) return cached
  const parsed = markdownParser.parse(source)
  const html = typeof parsed === 'string' ? parsed : ''
  writeCache(markdownCache, source, html)
  return html
}

const renderInlineMarkdown = (source: string) => {
  const cached = readCache(inlineMarkdownCache, source)
  if (cached !== undefined) return cached
  const parsed = inlineMarkdownParser.parseInline(source)
  const html = typeof parsed === 'string' ? parsed : ''
  writeCache(inlineMarkdownCache, source, html)
  return html
}

export interface MarkdownProps extends React.ComponentPropsWithoutRef<'div'> {
  source: string
}

interface InlineMarkdownProps extends TextProps {
  source: string
}

export const InlineMarkdown = forwardRef<HTMLParagraphElement, InlineMarkdownProps>((props, ref) => {
  const { source, ...others } = props

  const html = useMemo(() => renderInlineMarkdown(source), [source])

  return (
    <Text
      ref={ref}
      {...others}
      className={classes.inline}
      dangerouslySetInnerHTML={{
        __html: html,
      }}
    />
  )
})

export const ContentPlaceholder: FC = () => (
  <>
    <Skeleton height={14} mt={8} radius="xl" />
    <Skeleton height={14} mt={8} radius="xl" />
    <Skeleton height={14} mt={8} width="60%" radius="xl" />
    <Skeleton height={14} mt={8 + 14} radius="xl" />
    <Skeleton height={14} mt={8} radius="xl" />
    <Skeleton height={14} mt={8} width="30%" radius="xl" />
    <Skeleton height={14} mt={8 + 14} radius="xl" />
    <Skeleton height={14} mt={8} width="80%" radius="xl" />
  </>
)

const MarkdownRenderer: FC<Pick<MarkdownProps, 'source'>> = (props) => {
  const { source } = props

  const html = useMemo(() => renderMarkdown(source), [source])

  return <div className={classes.root} dangerouslySetInnerHTML={{ __html: html }} />
}

export const Markdown = forwardRef<HTMLDivElement, MarkdownProps>((props, ref) => {
  const { source, ...others } = props

  return (
    <Typography ref={ref} {...others}>
      <Suspense fallback={<ContentPlaceholder />}>
        <MarkdownRenderer source={source} />
      </Suspense>
    </Typography>
  )
})
