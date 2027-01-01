import { Mark, MarkProps } from '@mantine/core'
import { FC, Fragment, useMemo } from 'react'

interface HighlightedTextProps {
  text: string
  query?: string | null
  markProps?: MarkProps
}

const escapeRegExp = (value: string) => value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')

/**
 * Highlights every case-insensitive occurrence of `query` inside `text`.
 *
 * The query is treated as a literal string, so regex special characters in user
 * input cannot break the highlighting or match unintended text.
 */
export const HighlightedText: FC<HighlightedTextProps> = ({ text, query, markProps }) => {
  const trimmedQuery = query?.trim() ?? ''

  const parts = useMemo(() => {
    if (!trimmedQuery || !text) return null
    return text.split(new RegExp(`(${escapeRegExp(trimmedQuery)})`, 'gi'))
  }, [text, trimmedQuery])

  if (!parts) return <>{text}</>

  return (
    <>
      {parts.map((part, index) =>
        index % 2 === 1 ? (
          <Mark key={index} {...markProps}>
            {part}
          </Mark>
        ) : (
          <Fragment key={index}>{part}</Fragment>
        )
      )}
    </>
  )
}
