import { MantineSize, Text } from '@mantine/core'
import { FC, Fragment, useMemo } from 'react'
import { useTranslation } from 'react-i18next'
import { useLanguage } from '@Utils/I18n'
import {
  formatMetadataValue,
  getMetadataFieldDisplayValue,
  isEmptyMetadataValue,
  MetadataValues,
} from '@Utils/Metadata'
import { UserMetadataField } from '@Api'
import { MetadataValue } from './MetadataValue'

interface MetadataFieldsSummaryProps {
  fields?: UserMetadataField[] | null
  metadata?: MetadataValues | null
  phone?: string | null
  email?: string | null
  /** Text size of the summary and its values */
  size?: MantineSize
  /** Maximum number of lines before truncating */
  lineClamp?: number
  /** Show only the first N non-empty fields and summarize the rest as +N */
  maxItems?: number
  /** Render nothing instead of a placeholder when no field has a value */
  hideWhenEmpty?: boolean
  className?: string
}

export const MetadataFieldsSummary: FC<MetadataFieldsSummaryProps> = ({
  fields,
  metadata,
  phone,
  email,
  size = 'sm',
  lineClamp = 2,
  maxItems,
  hideWhenEmpty = false,
  className,
}) => {
  const { t } = useTranslation()
  const { locale } = useLanguage()

  const entries = useMemo(
    () =>
      (fields ?? [])
        .map((field) => ({
          field,
          value: getMetadataFieldDisplayValue(field, { metadata, phone, email }),
        }))
        .filter(({ value }) => !isEmptyMetadataValue(value)),
    [fields, metadata, phone, email]
  )

  if (entries.length === 0) {
    if (hideWhenEmpty) return null
    return (
      <Text size={size} c="dimmed" className={className}>
        —
      </Text>
    )
  }

  const title = entries
    .map(({ field, value }) => {
      const text = formatMetadataValue(field, value, locale, {
        yes: t('metadata.value.yes'),
        no: t('metadata.value.no'),
      })
      return `${field.displayName}: ${text}`
    })
    .join(' · ')

  const visibleEntries = maxItems && maxItems > 0 ? entries.slice(0, maxItems) : entries
  const restCount = entries.length - visibleEntries.length

  const content = visibleEntries.map(({ field, value }, index) => (
    <Fragment key={field.key}>
      {index > 0 && (
        <span style={{ color: 'var(--mantine-color-dimmed)' }} aria-hidden>
          {' · '}
        </span>
      )}
      <span style={{ color: 'var(--mantine-color-dimmed)' }}>{field.displayName}</span>
      <span style={{ color: 'var(--mantine-color-dimmed)' }}>: </span>
      <MetadataValue field={field} value={value} size={size} />
    </Fragment>
  ))

  if (restCount > 0) {
    return (
      <div
        title={title}
        className={className}
        style={{
          display: 'flex',
          alignItems: 'baseline',
          gap: '0.3rem',
          maxWidth: '100%',
          minWidth: 0,
          fontSize: 'var(--mantine-font-size-xs)',
          lineHeight: 'var(--mantine-line-height-xs)',
        }}
      >
        <Text
          size={size}
          lineClamp={lineClamp}
          style={{ flex: '1 1 auto', minWidth: 0, whiteSpace: 'normal', textWrap: 'wrap' }}
        >
          {content}
        </Text>
        <span style={{ flex: '0 0 auto', fontWeight: 600, color: 'var(--mantine-color-dimmed)' }}>+{restCount}</span>
      </div>
    )
  }

  return (
    <Text
      size={size}
      lineClamp={lineClamp}
      title={title}
      className={className}
      style={{ maxWidth: '100%', whiteSpace: 'normal', textWrap: 'wrap' }}
    >
      {visibleEntries.map(({ field, value }, index) => (
        <Fragment key={field.key}>
          {index > 0 && (
            <span style={{ color: 'var(--mantine-color-dimmed)' }} aria-hidden>
              {' · '}
            </span>
          )}
          <span style={{ color: 'var(--mantine-color-dimmed)' }}>{field.displayName}</span>
          <span style={{ color: 'var(--mantine-color-dimmed)' }}>: </span>
          <MetadataValue field={field} value={value} size={size} />
        </Fragment>
      ))}
    </Text>
  )
}
