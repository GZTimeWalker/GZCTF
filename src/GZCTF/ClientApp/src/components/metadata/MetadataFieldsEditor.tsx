import { Box, Input, MultiSelect, NumberInput, Select, Switch, TextInput, Textarea } from '@mantine/core'
import { DatePickerInput, DateTimePicker } from '@mantine/dates'
import cx from 'clsx'
import dayjs from 'dayjs'
import { FC, useId, useMemo } from 'react'
import { useTranslation } from 'react-i18next'
import {
  getCustomMetadataFields,
  getMetadataDateOnlyTimestamp,
  getMetadataDatePickerValue,
  getMetadataEditorValue,
  getMetadataFieldFullWidthKeys,
  getOwnRecordValue,
  MetadataMode,
  MetadataValues,
} from '@Utils/Metadata'
import { UserMetadataField, UserMetadataFieldType } from '@Api'
import classes from '@Styles/Metadata.module.css'
import { MetadataFieldLabel } from './MetadataFieldLabel'

interface MetadataFieldsEditorProps {
  fields?: UserMetadataField[] | null
  metadata?: MetadataValues | null
  onChange: (metadata: MetadataValues) => void
  mode?: MetadataMode
  disabled?: boolean
  numbered?: boolean
  layout?: 'rows' | 'grid'
  errors?: Record<string, string>
}

export const MetadataFieldsEditor: FC<MetadataFieldsEditorProps> = ({
  fields,
  metadata,
  onChange,
  mode = 'user',
  disabled,
  numbered = false,
  layout = 'rows',
  errors,
}) => {
  const editorFields = useMemo(() => getCustomMetadataFields(fields), [fields])
  const { t } = useTranslation()
  const baseId = useId()
  const grid = layout === 'grid'

  const wideKeys = useMemo(
    () => (grid ? getMetadataFieldFullWidthKeys(editorFields) : new Set<string>()),
    [editorFields, grid]
  )

  if (editorFields.length === 0) return null

  const inputId = (field: UserMetadataField) => `${baseId}-${field.key}`

  const updateField = (field: UserMetadataField, value: unknown) => {
    onChange(Object.fromEntries([...Object.entries(metadata ?? {}), [field.key, value]]))
  }

  const renderField = (field: UserMetadataField) => {
    const type = field.type ?? UserMetadataFieldType.Text
    const value = getMetadataEditorValue(field, metadata)
    const inputDisabled = Boolean(disabled) || (mode === 'user' && field.locked)
    const error = getOwnRecordValue(errors, field.key)
    const label = <MetadataFieldLabel field={field} mode={mode} showRequired />
    const common = {
      id: inputId(field),
      error,
      disabled: inputDisabled,
      'aria-required': field.required || undefined,
      ...(grid ? { label } : { 'aria-label': field.displayName }),
    }
    const clearButtonProps = { 'aria-label': t('common.button.clear') }

    switch (type) {
      case UserMetadataFieldType.Text:
      case UserMetadataFieldType.Email:
      case UserMetadataFieldType.Url:
      case UserMetadataFieldType.Phone: {
        const inputType =
          type === UserMetadataFieldType.Email
            ? 'email'
            : type === UserMetadataFieldType.Url
              ? 'url'
              : type === UserMetadataFieldType.Phone
                ? 'tel'
                : 'text'
        return (
          <TextInput
            {...common}
            type={inputType}
            value={typeof value === 'string' ? value : ''}
            maxLength={field.maxLength ?? undefined}
            onChange={(event) => updateField(field, event.currentTarget.value)}
          />
        )
      }

      case UserMetadataFieldType.TextArea:
        return (
          <Textarea
            {...common}
            value={typeof value === 'string' ? value : ''}
            maxLength={field.maxLength ?? undefined}
            autosize
            minRows={2}
            maxRows={6}
            onChange={(event) => updateField(field, event.currentTarget.value)}
          />
        )

      case UserMetadataFieldType.Number:
        return (
          <NumberInput
            {...common}
            value={value === null ? '' : (value as number)}
            min={field.minValue ?? undefined}
            max={field.maxValue ?? undefined}
            onChange={(next) => {
              if (next === '' || next === null) {
                updateField(field, null)
                return
              }
              const parsed = typeof next === 'number' ? next : Number(next)
              updateField(field, Number.isFinite(parsed) ? parsed : null)
            }}
          />
        )

      case UserMetadataFieldType.Boolean:
        if (grid) {
          return (
            <Input.Wrapper
              id={inputId(field)}
              label={label}
              error={error}
              errorProps={{ id: `${inputId(field)}-error` }}
            >
              <Box
                data-switch-control
                className={classes.switchControl}
                data-disabled={inputDisabled || undefined}
                data-error={error ? true : undefined}
              >
                <Switch
                  id={inputId(field)}
                  aria-label={field.displayName}
                  aria-required={field.required || undefined}
                  aria-invalid={error ? true : undefined}
                  aria-describedby={error ? `${inputId(field)}-error` : undefined}
                  checked={Boolean(value)}
                  disabled={inputDisabled}
                  onChange={(event) => updateField(field, event.currentTarget.checked)}
                />
              </Box>
            </Input.Wrapper>
          )
        }
        return (
          <Box className={classes.switchField}>
            <Switch
              {...common}
              checked={Boolean(value)}
              onChange={(event) => updateField(field, event.currentTarget.checked)}
            />
          </Box>
        )

      case UserMetadataFieldType.Select:
        return (
          <Select
            {...common}
            data={field.options ?? []}
            value={typeof value === 'string' ? value : null}
            clearable
            clearButtonProps={clearButtonProps}
            onChange={(next) => updateField(field, next ?? null)}
          />
        )

      case UserMetadataFieldType.MultiSelect:
        return (
          <MultiSelect
            {...common}
            data={field.options ?? []}
            value={Array.isArray(value) ? value : []}
            clearable
            clearButtonProps={clearButtonProps}
            onChange={(next) => updateField(field, next)}
          />
        )

      case UserMetadataFieldType.Date:
      case UserMetadataFieldType.DateTime: {
        const dateValue = typeof value === 'number' && Number.isFinite(value) ? new Date(value) : null
        if (type === UserMetadataFieldType.Date) {
          return (
            <DatePickerInput
              {...common}
              valueFormat="L"
              clearable
              value={getMetadataDatePickerValue(value)}
              clearButtonProps={clearButtonProps}
              onChange={(next) => updateField(field, getMetadataDateOnlyTimestamp(next))}
            />
          )
        }
        return (
          <DateTimePicker
            {...common}
            valueFormat="L LT"
            clearable
            value={dateValue}
            clearButtonProps={clearButtonProps}
            onChange={(next) => updateField(field, next ? dayjs(next).valueOf() : null)}
          />
        )
      }

      default:
        return null
    }
  }

  return (
    <div className={grid ? classes.fieldGrid : classes.fieldList}>
      {editorFields.map((field, index) => {
        const wide = grid && wideKeys.has(field.key)

        return (
          <div
            key={field.key}
            className={cx(
              classes.fieldRow,
              grid && classes.fieldRowGrid,
              wide && classes.fieldRowWide,
              numbered && !grid && classes.fieldRowNumbered
            )}
            data-metadata-key={field.key}
          >
            {numbered && !grid && (
              <span className={classes.fieldIndex} aria-hidden>
                {String(index + 1).padStart(2, '0')}
              </span>
            )}
            {!grid && (
              <label className={classes.fieldLabel} htmlFor={inputId(field)}>
                <MetadataFieldLabel field={field} mode={mode} showRequired />
              </label>
            )}
            <div className={classes.fieldControl}>{renderField(field)}</div>
          </div>
        )
      })}
    </div>
  )
}
