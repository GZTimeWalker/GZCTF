import {
  mdiCalendar,
  mdiCalendarClock,
  mdiEmailOutline,
  mdiFormDropdown,
  mdiFormTextarea,
  mdiFormTextbox,
  mdiFormatListChecks,
  mdiLinkVariant,
  mdiNumeric,
  mdiPhoneOutline,
  mdiToggleSwitchOutline,
} from '@mdi/js'
import dayjs from 'dayjs'
import utc from 'dayjs/plugin/utc'
import { UserMetadataField, UserMetadataFieldSource, UserMetadataFieldType } from '@Api'

dayjs.extend(utc)

export type MetadataValues = Record<string, any>
export type MetadataMode = 'user' | 'admin'

/** Own-property lookup that is safe for `__proto__` keys. */
export const getOwnRecordValue = <T>(record: Record<string, T> | null | undefined, key: string): T | undefined => {
  if (record === null || record === undefined || !Object.prototype.hasOwnProperty.call(record, key)) {
    return undefined
  }
  return record[key]
}

const MILLISECONDS_PER_DAY = 24 * 60 * 60 * 1000

/**
 * Date-only values use UTC-midnight epoch milliseconds. Legacy non-midnight values are
 * truncated with UTC components so every timezone maps them to the same day.
 */
export const normalizeDateOnlyValue = (value: unknown): number | null => {
  const timestamp =
    typeof value === 'number' ? value : typeof value === 'string' && value.trim() !== '' ? Number(value) : Number.NaN
  if (!Number.isFinite(timestamp)) return null

  const date = new Date(timestamp)
  if (Number.isNaN(date.getTime())) return null
  if (timestamp % MILLISECONDS_PER_DAY === 0) return timestamp

  return Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate())
}

export const getMetadataDatePickerValue = (value: unknown): string | null => {
  const normalized = normalizeDateOnlyValue(value)
  return normalized === null ? null : dayjs.utc(normalized).format('YYYY-MM-DD')
}

export const getMetadataDateOnlyTimestamp = (value: Date | string | null | undefined): number | null => {
  if (value === null || value === undefined || value === '') return null

  if (value instanceof Date) {
    if (Number.isNaN(value.getTime())) return null
    return Date.UTC(value.getUTCFullYear(), value.getUTCMonth(), value.getUTCDate())
  }

  const match = /^(\d{4})-(\d{1,2})-(\d{1,2})/.exec(value.trim())
  if (match) {
    const timestamp = Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]))
    return Number.isFinite(timestamp) ? timestamp : null
  }

  const parsed = dayjs.utc(value)
  if (!parsed.isValid()) return null
  return Date.UTC(parsed.year(), parsed.month(), parsed.date())
}

export const MetadataFieldTypes: UserMetadataFieldType[] = [
  UserMetadataFieldType.Text,
  UserMetadataFieldType.TextArea,
  UserMetadataFieldType.Number,
  UserMetadataFieldType.Boolean,
  UserMetadataFieldType.Email,
  UserMetadataFieldType.Url,
  UserMetadataFieldType.Phone,
  UserMetadataFieldType.Select,
  UserMetadataFieldType.MultiSelect,
  UserMetadataFieldType.Date,
  UserMetadataFieldType.DateTime,
]

export const MetadataFieldTypeI18nKeys: Record<UserMetadataFieldType, string> = {
  [UserMetadataFieldType.Text]: 'metadata.type.text',
  [UserMetadataFieldType.TextArea]: 'metadata.type.textarea',
  [UserMetadataFieldType.Number]: 'metadata.type.number',
  [UserMetadataFieldType.Boolean]: 'metadata.type.boolean',
  [UserMetadataFieldType.DateTime]: 'metadata.type.datetime',
  [UserMetadataFieldType.Date]: 'metadata.type.date',
  [UserMetadataFieldType.Select]: 'metadata.type.select',
  [UserMetadataFieldType.MultiSelect]: 'metadata.type.multiselect',
  [UserMetadataFieldType.Email]: 'metadata.type.email',
  [UserMetadataFieldType.Url]: 'metadata.type.url',
  [UserMetadataFieldType.Phone]: 'metadata.type.phone',
}

export const MetadataFieldTypeIcons: Record<UserMetadataFieldType, string> = {
  [UserMetadataFieldType.Text]: mdiFormTextbox,
  [UserMetadataFieldType.TextArea]: mdiFormTextarea,
  [UserMetadataFieldType.Number]: mdiNumeric,
  [UserMetadataFieldType.Boolean]: mdiToggleSwitchOutline,
  [UserMetadataFieldType.DateTime]: mdiCalendarClock,
  [UserMetadataFieldType.Date]: mdiCalendar,
  [UserMetadataFieldType.Select]: mdiFormDropdown,
  [UserMetadataFieldType.MultiSelect]: mdiFormatListChecks,
  [UserMetadataFieldType.Email]: mdiEmailOutline,
  [UserMetadataFieldType.Url]: mdiLinkVariant,
  [UserMetadataFieldType.Phone]: mdiPhoneOutline,
}

export const MetadataFieldTypeColors: Record<UserMetadataFieldType, string> = {
  [UserMetadataFieldType.Text]: 'blue',
  [UserMetadataFieldType.TextArea]: 'cyan',
  [UserMetadataFieldType.Number]: 'violet',
  [UserMetadataFieldType.Boolean]: 'orange',
  [UserMetadataFieldType.DateTime]: 'grape',
  [UserMetadataFieldType.Date]: 'grape',
  [UserMetadataFieldType.Select]: 'teal',
  [UserMetadataFieldType.MultiSelect]: 'green',
  [UserMetadataFieldType.Email]: 'indigo',
  [UserMetadataFieldType.Url]: 'lime',
  [UserMetadataFieldType.Phone]: 'pink',
}

const TextLikeTypes: UserMetadataFieldType[] = [
  UserMetadataFieldType.Text,
  UserMetadataFieldType.TextArea,
  UserMetadataFieldType.Email,
  UserMetadataFieldType.Url,
  UserMetadataFieldType.Phone,
]

const OptionTypes: UserMetadataFieldType[] = [UserMetadataFieldType.Select, UserMetadataFieldType.MultiSelect]

export const getMetadataFieldType = (field: UserMetadataField): UserMetadataFieldType =>
  field.type ?? UserMetadataFieldType.Text

export const isMetadataTextType = (type?: UserMetadataFieldType) => type !== undefined && TextLikeTypes.includes(type)

export const isMetadataOptionType = (type?: UserMetadataFieldType) => type !== undefined && OptionTypes.includes(type)

export const sortMetadataFields = (fields?: UserMetadataField[] | null): UserMetadataField[] =>
  [...(fields ?? [])].sort((a, b) => {
    const orderDiff = (a.order ?? 0) - (b.order ?? 0)
    if (orderDiff !== 0) return orderDiff
    return (a.key ?? '').localeCompare(b.key ?? '')
  })

export const getDisplayMetadataFields = (
  fields?: UserMetadataField[] | null,
  includeHidden = false
): UserMetadataField[] => sortMetadataFields(fields).filter((field) => includeHidden || !field.hidden)

export const isBuiltinMetadataField = (field: UserMetadataField) =>
  field.source !== undefined && field.source !== UserMetadataFieldSource.Custom

export const getCustomMetadataFields = (fields?: UserMetadataField[] | null): UserMetadataField[] =>
  sortMetadataFields(fields).filter((field) => !isBuiltinMetadataField(field))

export const getBuiltinMetadataFields = (fields?: UserMetadataField[] | null): UserMetadataField[] =>
  sortMetadataFields(fields).filter(isBuiltinMetadataField)

const prefersFullWidth = (field: UserMetadataField): boolean => {
  const type = getMetadataFieldType(field)
  return (
    type === UserMetadataFieldType.TextArea ||
    type === UserMetadataFieldType.Url ||
    (type === UserMetadataFieldType.Text && (field.maxLength ?? 0) > 96)
  )
}

/**
 * Keys that should span both columns of a two-column metadata grid.
 *
 * Even field counts pair up into full rows, so every field stays half width
 * (including multi-selects). With an odd count one field at an odd position
 * spans the full row to avoid an orphaned half row; multi-line/long fields are
 * preferred, and multi-selects never take the full row unless there is no
 * other option.
 */
export const getMetadataFieldFullWidthKeys = (fields?: UserMetadataField[] | null): Set<string> => {
  const items = sortMetadataFields(fields)
  const keys = new Set<string>()

  if (items.length === 0 || items.length % 2 === 0) return keys

  for (let index = items.length - 1; index >= 0; index -= 2) {
    if (prefersFullWidth(items[index])) {
      keys.add(items[index].key)
      return keys
    }
  }

  for (let index = items.length - 1; index >= 0; index -= 2) {
    if (getMetadataFieldType(items[index]) !== UserMetadataFieldType.MultiSelect) {
      keys.add(items[index].key)
      return keys
    }
  }

  keys.add(items[items.length - 1].key)
  return keys
}

export const isEmptyMetadataValue = (value: unknown) => {
  if (value === null || value === undefined) return true
  if (typeof value === 'string') return value.trim().length === 0
  if (Array.isArray(value)) return value.length === 0
  return false
}

/**
 * Raw default value from the field definition.
 *
 * The API serializes `JsonDocument` as its raw JSON value even though the generated
 * OpenAPI type describes it as a `JsonDocument` object.
 */
export const getMetadataDefaultValue = (field: UserMetadataField): unknown => {
  const value = field.defaultValue as unknown
  if (value === null || value === undefined) return undefined
  return value
}

export const getMetadataEditorValue = (
  field: UserMetadataField,
  metadata?: MetadataValues | null
): string | number | boolean | string[] | null => {
  const type = getMetadataFieldType(field)
  const hasValue =
    metadata !== null && metadata !== undefined && Object.prototype.hasOwnProperty.call(metadata, field.key)
  let raw: unknown = hasValue ? metadata?.[field.key] : getMetadataDefaultValue(field)

  if (raw === undefined) {
    switch (type) {
      case UserMetadataFieldType.Boolean:
        return false
      case UserMetadataFieldType.MultiSelect:
        return []
      case UserMetadataFieldType.Number:
      case UserMetadataFieldType.Date:
      case UserMetadataFieldType.DateTime:
      case UserMetadataFieldType.Select:
        return null
      default:
        return ''
    }
  }

  switch (type) {
    case UserMetadataFieldType.Text:
    case UserMetadataFieldType.TextArea:
    case UserMetadataFieldType.Email:
    case UserMetadataFieldType.Url:
    case UserMetadataFieldType.Phone:
      return raw === null ? '' : String(raw)
    case UserMetadataFieldType.Select:
      return raw === null || raw === '' ? null : String(raw)
    case UserMetadataFieldType.Number: {
      if (raw === null || raw === '') return null
      const value = Number(raw)
      return Number.isFinite(value) ? value : null
    }
    case UserMetadataFieldType.Date: {
      if (raw === null || raw === '') return null
      return normalizeDateOnlyValue(raw)
    }
    case UserMetadataFieldType.DateTime: {
      if (raw === null || raw === '') return null
      const value = Number(raw)
      return Number.isFinite(value) ? value : null
    }
    case UserMetadataFieldType.Boolean:
      return raw === true || raw === 'true'
    case UserMetadataFieldType.MultiSelect:
      return Array.isArray(raw) ? raw.map((value) => String(value)) : raw === null ? [] : [String(raw)]
    default:
      return raw === null ? '' : String(raw)
  }
}

export const getMetadataDisplayValue = (field: UserMetadataField, metadata?: MetadataValues | null): unknown => {
  if (metadata === null || metadata === undefined) return undefined
  if (!Object.prototype.hasOwnProperty.call(metadata, field.key)) return undefined
  return metadata[field.key]
}

export interface MetadataDisplaySource {
  metadata?: MetadataValues | null
  phone?: string | null
  email?: string | null
}

export const getMetadataFieldDisplayValue = (
  field: UserMetadataField,
  source?: MetadataDisplaySource | null
): unknown => {
  switch (field.source) {
    case UserMetadataFieldSource.Phone:
      return source?.phone
    case UserMetadataFieldSource.Email:
      return source?.email
    default:
      return getMetadataDisplayValue(field, source?.metadata)
  }
}

export const formatMetadataValue = (
  field: UserMetadataField,
  value: unknown,
  locale: string,
  labels: { yes: string; no: string }
): string => {
  if (isEmptyMetadataValue(value)) return ''

  const type = getMetadataFieldType(field)
  switch (type) {
    case UserMetadataFieldType.Boolean:
      return value === true || value === 'true' ? labels.yes : labels.no
    case UserMetadataFieldType.Number: {
      const numberValue = typeof value === 'number' ? value : Number(value)
      return Number.isFinite(numberValue) ? new Intl.NumberFormat(locale).format(numberValue) : String(value)
    }
    case UserMetadataFieldType.Date: {
      const timestamp = normalizeDateOnlyValue(value)
      if (timestamp !== null) {
        return dayjs.utc(timestamp).locale(locale).format('ll')
      }
      return String(value)
    }
    case UserMetadataFieldType.DateTime: {
      const timestamp = typeof value === 'number' ? value : Number(value)
      if (Number.isFinite(timestamp)) {
        const date = dayjs(timestamp)
        if (date.isValid()) {
          return date.locale(locale).format('lll')
        }
      }
      return String(value)
    }
    case UserMetadataFieldType.MultiSelect:
      return Array.isArray(value) ? value.map((item) => String(item)).join(', ') : String(value)
    default:
      if (typeof value === 'object') return JSON.stringify(value)
      return String(value)
  }
}

const toMetadataPayloadValue = (field: UserMetadataField, value: unknown): unknown => {
  if (value === null || value === undefined) return null

  const type = getMetadataFieldType(field)
  switch (type) {
    case UserMetadataFieldType.Boolean:
      return Boolean(value)
    case UserMetadataFieldType.MultiSelect:
      return Array.isArray(value) && value.length > 0 ? value.filter((item) => item !== '') : null
    case UserMetadataFieldType.Number:
    case UserMetadataFieldType.DateTime: {
      if (value === '') return null
      const numberValue = typeof value === 'number' ? value : Number(value)
      return Number.isFinite(numberValue) ? numberValue : null
    }
    case UserMetadataFieldType.Date:
      return normalizeDateOnlyValue(value)
    case UserMetadataFieldType.Select:
      return value === '' ? null : value
    default:
      return value === '' ? null : value
  }
}

export const buildMetadataPayload = (
  fields: UserMetadataField[] | null | undefined,
  metadata: MetadataValues | null | undefined,
  mode: MetadataMode = 'user'
): MetadataValues => {
  const entries: [string, unknown][] = []

  for (const field of sortMetadataFields(fields)) {
    if (isBuiltinMetadataField(field)) continue
    if (mode === 'user' && field.locked) continue
    entries.push([field.key, toMetadataPayloadValue(field, getMetadataEditorValue(field, metadata))])
  }

  // Object.fromEntries keeps `__proto__` as an own key.
  return Object.fromEntries(entries)
}

export interface MetadataFieldDraft {
  key: string
  displayName: string
  type: UserMetadataFieldType
  required: boolean
  hidden: boolean
  locked: boolean
  order: number
  defaultValue: unknown
  maxLength: number | null
  minValue: number | null
  maxValue: number | null
  options: string[]
  pattern: string
}

export type MetadataFieldDraftField =
  'key' | 'displayName' | 'order' | 'options' | 'maxLength' | 'minValue' | 'maxValue'

export type MetadataFieldDraftErrors = Partial<Record<MetadataFieldDraftField, string>>

export const createMetadataFieldDraft = (field?: UserMetadataField | null): MetadataFieldDraft => {
  const type = field?.type ?? UserMetadataFieldType.Text
  return {
    key: field?.key ?? '',
    displayName: field?.displayName ?? '',
    type,
    required: field?.required ?? false,
    hidden: field?.hidden ?? false,
    locked: field?.locked ?? false,
    order: field?.order ?? 0,
    defaultValue: field ? (field.defaultValue as unknown) : null,
    maxLength: field?.maxLength ?? null,
    minValue: field?.minValue ?? null,
    maxValue: field?.maxValue ?? null,
    options: [...(field?.options ?? [])],
    pattern: field?.pattern ?? '',
  }
}

export const getMetadataFieldDraftErrors = (draft: MetadataFieldDraft): MetadataFieldDraftErrors => {
  const errors: MetadataFieldDraftErrors = {}
  if (!draft.key.trim()) errors.key = 'metadata.validation.key_required'
  if (!draft.displayName.trim()) errors.displayName = 'metadata.validation.display_name_required'
  if (!Number.isInteger(draft.order)) errors.order = 'metadata.validation.order_invalid'

  if (isMetadataOptionType(draft.type)) {
    const options = draft.options.map((option) => option.trim()).filter(Boolean)
    if (options.length === 0) errors.options = 'metadata.validation.options_required'
  }

  if (isMetadataTextType(draft.type) && draft.maxLength !== null) {
    if (!Number.isInteger(draft.maxLength)) errors.maxLength = 'metadata.validation.number_invalid'
    else if (draft.maxLength <= 0) errors.maxLength = 'metadata.validation.max_length_invalid'
  }

  if (draft.type === UserMetadataFieldType.Number) {
    if (draft.minValue !== null && !Number.isInteger(draft.minValue)) {
      errors.minValue = 'metadata.validation.number_invalid'
    }
    if (draft.maxValue !== null && !Number.isInteger(draft.maxValue)) {
      errors.maxValue = 'metadata.validation.number_invalid'
    }
    if (
      draft.minValue !== null &&
      draft.maxValue !== null &&
      Number.isInteger(draft.minValue) &&
      Number.isInteger(draft.maxValue) &&
      draft.minValue > draft.maxValue
    ) {
      errors.maxValue = 'metadata.validation.min_max_invalid'
    }
  }

  return errors
}

const normalizeFieldDefaultValue = (draft: MetadataFieldDraft): unknown => {
  const value = draft.defaultValue
  const type = draft.type
  switch (type) {
    case UserMetadataFieldType.Text:
    case UserMetadataFieldType.TextArea:
    case UserMetadataFieldType.Email:
    case UserMetadataFieldType.Url:
    case UserMetadataFieldType.Phone:
    case UserMetadataFieldType.Select:
      return typeof value === 'string' && value.length > 0 ? value : null
    case UserMetadataFieldType.MultiSelect:
      return Array.isArray(value) && value.length > 0 ? value.map((item) => String(item)) : null
    case UserMetadataFieldType.Number:
    case UserMetadataFieldType.DateTime:
      return typeof value === 'number' && Number.isFinite(value) ? value : null
    case UserMetadataFieldType.Date:
      return normalizeDateOnlyValue(value)
    case UserMetadataFieldType.Boolean:
      return typeof value === 'boolean' ? value : null
    default:
      return null
  }
}

export const buildMetadataFieldPayload = (draft: MetadataFieldDraft): UserMetadataField => {
  const options = isMetadataOptionType(draft.type)
    ? Array.from(new Set(draft.options.map((option) => option.trim()).filter(Boolean)))
    : null
  const maxLength = isMetadataTextType(draft.type) && Number.isInteger(draft.maxLength) ? draft.maxLength : null
  const pattern = isMetadataTextType(draft.type) && draft.pattern.trim() ? draft.pattern.trim() : null
  const isNumber = draft.type === UserMetadataFieldType.Number
  const minValue = isNumber && Number.isInteger(draft.minValue) ? draft.minValue : null
  const maxValue = isNumber && Number.isInteger(draft.maxValue) ? draft.maxValue : null

  const payload = {
    key: draft.key.trim(),
    displayName: draft.displayName.trim(),
    type: draft.type,
    required: draft.required,
    hidden: draft.hidden,
    locked: draft.locked,
    order: Number.isInteger(draft.order) ? draft.order : 0,
    defaultValue: normalizeFieldDefaultValue(draft),
    maxLength,
    minValue,
    maxValue,
    options,
    pattern,
  }

  return payload as unknown as UserMetadataField
}
