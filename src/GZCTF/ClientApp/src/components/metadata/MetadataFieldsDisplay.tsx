import { Group, Text } from '@mantine/core'
import cx from 'clsx'
import { FC, useMemo } from 'react'
import {
  getDisplayMetadataFields,
  getMetadataFieldDisplayValue,
  getMetadataFieldType,
  getMetadataFieldFullWidthKeys,
  isEmptyMetadataValue,
  MetadataMode,
  MetadataValues,
} from '@Utils/Metadata'
import { UserMetadataField, UserMetadataFieldType } from '@Api'
import classes from '@Styles/Metadata.module.css'
import { MetadataFieldLabel } from './MetadataFieldLabel'
import { MetadataValue } from './MetadataValue'

interface MetadataFieldsDisplayProps {
  fields?: UserMetadataField[] | null
  metadata?: MetadataValues | null
  builtinValues?: {
    phone?: string | null
    email?: string | null
  }
  mode?: MetadataMode
  layout?: 'inline' | 'grid'
  showEmpty?: boolean
  includeHidden?: boolean
  size?: 'xs' | 'sm' | 'md'
  className?: string
}

export const MetadataFieldsDisplay: FC<MetadataFieldsDisplayProps> = ({
  fields,
  metadata,
  builtinValues,
  mode = 'user',
  layout = 'inline',
  showEmpty = true,
  includeHidden = false,
  size = 'sm',
  className,
}) => {
  const visibleFields = useMemo(() => getDisplayMetadataFields(fields, includeHidden), [fields, includeHidden])
  const items = useMemo(
    () =>
      visibleFields
        .map((field) => ({
          field,
          value: getMetadataFieldDisplayValue(field, {
            metadata,
            phone: builtinValues?.phone,
            email: builtinValues?.email,
          }),
        }))
        .filter(({ value }) => showEmpty || !isEmptyMetadataValue(value)),
    [visibleFields, metadata, builtinValues, showEmpty]
  )

  const wideKeys = useMemo(
    () => (layout === 'grid' ? getMetadataFieldFullWidthKeys(items.map(({ field }) => field)) : new Set<string>()),
    [items, layout]
  )

  if (items.length === 0) return null

  if (layout === 'grid') {
    return (
      <div className={cx(classes.valueGrid, className)}>
        {items.map(({ field, value }) => (
          <div
            key={field.key}
            className={cx(classes.valueItem, wideKeys.has(field.key) && classes.valueItemWide)}
            data-field-key={field.key}
          >
            <Text size="xs" c="dimmed" component="div" className={classes.valueLabel}>
              <MetadataFieldLabel field={field} mode={mode} />
            </Text>
            <MetadataValue
              field={field}
              value={value}
              size={size}
              lineClamp={wideKeys.has(field.key) ? undefined : 2}
              className={classes.valueText}
              style={
                getMetadataFieldType(field) === UserMetadataFieldType.TextArea ? { whiteSpace: 'pre-wrap' } : undefined
              }
            />
          </div>
        ))}
      </div>
    )
  }

  return (
    <Group gap="md" wrap="wrap" style={{ rowGap: 4 }} className={cx(classes.inlineList, className)}>
      {items.map(({ field, value }) => (
        <Group key={field.key} gap={4} wrap="nowrap" align="baseline" className={classes.inlineItem}>
          <Text size="xs" c="dimmed" component="span" style={{ flexShrink: 0 }}>
            <MetadataFieldLabel field={field} mode={mode} />
          </Text>
          <MetadataValue field={field} value={value} size={size} lineClamp={1} className={classes.inlineValue} />
        </Group>
      ))}
    </Group>
  )
}
