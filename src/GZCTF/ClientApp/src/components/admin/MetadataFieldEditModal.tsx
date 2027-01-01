import {
  Button,
  Divider,
  Group,
  Modal,
  MultiSelect,
  NumberInput,
  ScrollArea,
  Select,
  SimpleGrid,
  Stack,
  Switch,
  TagsInput,
  Text,
  Textarea,
  TextInput,
} from '@mantine/core'
import { DatePickerInput, DateTimePicker } from '@mantine/dates'
import { showNotification } from '@mantine/notifications'
import { mdiCheck } from '@mdi/js'
import { Icon } from '@mdi/react'
import dayjs from 'dayjs'
import { FC, ReactNode, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SwitchLabel } from '@Components/admin/SwitchLabel'
import { MaxUserMetadataDisplayNameLength, MaxUserMetadataKeyLength, MaxUserMetadataPatternLength } from '@Utils/Limits'
import {
  buildMetadataFieldPayload,
  createMetadataFieldDraft,
  getMetadataDateOnlyTimestamp,
  getMetadataDatePickerValue,
  getMetadataFieldDraftErrors,
  isMetadataOptionType,
  isMetadataTextType,
  MetadataFieldDraft,
  MetadataFieldDraftErrors,
  MetadataFieldTypes,
  MetadataFieldTypeI18nKeys,
} from '@Utils/Metadata'
import { showErrorMsg } from '@Utils/Shared'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import api, { UserMetadataField, UserMetadataFieldSource, UserMetadataFieldType } from '@Api'
import misc from '@Styles/Misc.module.css'

interface MetadataFieldEditModalProps {
  field?: UserMetadataField | null
  opened: boolean
  onClose: () => void
  onSaved: () => void | Promise<void>
}

const parseNullableNumber = (value: string | number | null | undefined): number | null => {
  if (value === null || value === undefined || value === '') return null
  const parsed = typeof value === 'number' ? value : Number(value)
  return Number.isFinite(parsed) ? parsed : null
}

const parseOrder = (value: string | number | null | undefined): number => {
  if (value === null || value === undefined || value === '') return Number.NaN
  return typeof value === 'number' ? value : Number(value)
}

export const MetadataFieldEditModal: FC<MetadataFieldEditModalProps> = ({ field, opened, onClose, onSaved }) => {
  const { t } = useTranslation()
  const isEdit = Boolean(field)
  const isBuiltin = Boolean(field?.source && field.source !== UserMetadataFieldSource.Custom)

  const [draft, setDraft] = useState<MetadataFieldDraft>(() => createMetadataFieldDraft(field))
  const [showErrors, setShowErrors] = useState(false)
  const [disabled, setDisabled] = useState(false)

  const errors = useMemo(() => getMetadataFieldDraftErrors(draft), [draft])

  const optionValues = useMemo(
    () => Array.from(new Set(draft.options.map((option) => option.trim()).filter(Boolean))),
    [draft.options]
  )

  const typeOptions = useMemo(
    () => MetadataFieldTypes.map((type) => ({ value: type, label: t(MetadataFieldTypeI18nKeys[type]) })),
    [t]
  )

  useSyncOnChange([field, opened], () => {
    setDraft(createMetadataFieldDraft(field))
    setShowErrors(false)
  })

  const updateDraft = (patch: Partial<MetadataFieldDraft>) => {
    setDraft((prev) => ({ ...prev, ...patch }))
  }

  const errorMessage = (key: keyof MetadataFieldDraftErrors) => {
    const error = errors[key]
    return showErrors && error ? t(error) : undefined
  }

  const onTypeChange = (value: string | null) => {
    if (!value) return
    const type = value as UserMetadataFieldType

    setDraft((prev) => ({
      ...prev,
      type,
      defaultValue: null,
      maxLength: isMetadataTextType(type) ? prev.maxLength : null,
      pattern: isMetadataTextType(type) ? prev.pattern : '',
      minValue: type === UserMetadataFieldType.Number ? prev.minValue : null,
      maxValue: type === UserMetadataFieldType.Number ? prev.maxValue : null,
      options: isMetadataOptionType(type) ? prev.options : [],
    }))
  }

  const onSave = async () => {
    const draftErrors = getMetadataFieldDraftErrors(draft)
    if (Object.keys(draftErrors).length > 0) {
      setShowErrors(true)
      return
    }

    const payload = buildMetadataFieldPayload(draft)
    setDisabled(true)

    try {
      if (field?.key) {
        await api.metadata.metadataUpdate(field.key, payload)
      } else {
        await api.metadata.metadataCreate(payload)
      }

      showNotification({
        color: 'teal',
        message: t(isEdit ? 'metadata.notification.updated' : 'metadata.notification.created'),
        icon: <Icon path={mdiCheck} size={1} />,
      })

      await onSaved()
      onClose()
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  const renderDefaultValue = (): ReactNode => {
    const value = draft.defaultValue
    const label = t('metadata.field.default_value')
    const description = t('metadata.desc.default_value')
    const placeholder = t('metadata.placeholder.default_value')

    switch (draft.type) {
      case UserMetadataFieldType.TextArea:
        return (
          <Textarea
            label={label}
            description={description}
            placeholder={placeholder}
            value={typeof value === 'string' ? value : ''}
            disabled={disabled}
            autosize
            minRows={2}
            maxRows={4}
            maxLength={typeof draft.maxLength === 'number' && draft.maxLength > 0 ? draft.maxLength : undefined}
            onChange={(event) => updateDraft({ defaultValue: event.currentTarget.value })}
          />
        )

      case UserMetadataFieldType.Text:
      case UserMetadataFieldType.Email:
      case UserMetadataFieldType.Url:
      case UserMetadataFieldType.Phone:
        return (
          <TextInput
            label={label}
            description={description}
            placeholder={placeholder}
            value={typeof value === 'string' ? value : ''}
            disabled={disabled}
            maxLength={typeof draft.maxLength === 'number' && draft.maxLength > 0 ? draft.maxLength : undefined}
            onChange={(event) => updateDraft({ defaultValue: event.currentTarget.value })}
          />
        )

      case UserMetadataFieldType.Number:
        return (
          <NumberInput
            label={label}
            description={description}
            placeholder={placeholder}
            value={typeof value === 'number' && Number.isFinite(value) ? value : ''}
            disabled={disabled}
            onChange={(next) => updateDraft({ defaultValue: parseNullableNumber(next) })}
          />
        )

      case UserMetadataFieldType.Boolean:
        return (
          <Select
            label={label}
            description={description}
            placeholder={placeholder}
            data={[
              { value: 'true', label: t('metadata.value.yes') },
              { value: 'false', label: t('metadata.value.no') },
            ]}
            value={value === true ? 'true' : value === false ? 'false' : null}
            clearable
            disabled={disabled}
            onChange={(next) => updateDraft({ defaultValue: next === 'true' ? true : next === 'false' ? false : null })}
          />
        )

      case UserMetadataFieldType.Select:
        return (
          <Select
            label={label}
            description={description}
            placeholder={placeholder}
            data={optionValues}
            value={typeof value === 'string' && value.length > 0 ? value : null}
            clearable
            disabled={disabled}
            onChange={(next) => updateDraft({ defaultValue: next ?? null })}
          />
        )

      case UserMetadataFieldType.MultiSelect:
        return (
          <MultiSelect
            label={label}
            description={description}
            placeholder={placeholder}
            data={optionValues}
            value={Array.isArray(value) ? value.map((item) => String(item)) : []}
            clearable
            disabled={disabled}
            onChange={(next) => updateDraft({ defaultValue: next.length > 0 ? next : null })}
          />
        )

      case UserMetadataFieldType.Date:
      case UserMetadataFieldType.DateTime: {
        const dateValue = typeof value === 'number' && Number.isFinite(value) ? new Date(value) : null

        if (draft.type === UserMetadataFieldType.Date) {
          return (
            <DatePickerInput
              label={label}
              description={description}
              placeholder={placeholder}
              valueFormat="L"
              clearable
              value={getMetadataDatePickerValue(value)}
              disabled={disabled}
              onChange={(next) => updateDraft({ defaultValue: getMetadataDateOnlyTimestamp(next) })}
            />
          )
        }

        return (
          <DateTimePicker
            label={label}
            description={description}
            placeholder={placeholder}
            valueFormat="L LT"
            clearable
            value={dateValue}
            disabled={disabled}
            onChange={(next) => updateDraft({ defaultValue: next ? dayjs(next).valueOf() : null })}
          />
        )
      }

      default:
        return null
    }
  }

  const renderConstraints = (): ReactNode => {
    if (isMetadataTextType(draft.type)) {
      return (
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <NumberInput
            label={t('metadata.field.max_length')}
            description={t('metadata.desc.max_length')}
            value={draft.maxLength ?? ''}
            disabled={disabled}
            allowDecimal={false}
            error={errorMessage('maxLength')}
            onChange={(next) => updateDraft({ maxLength: parseNullableNumber(next) })}
          />
          <TextInput
            label={t('metadata.field.pattern')}
            description={t('metadata.desc.pattern')}
            placeholder={t('metadata.placeholder.pattern')}
            value={draft.pattern}
            maxLength={MaxUserMetadataPatternLength}
            disabled={disabled}
            onChange={(event) => updateDraft({ pattern: event.currentTarget.value })}
          />
        </SimpleGrid>
      )
    }

    if (draft.type === UserMetadataFieldType.Number) {
      return (
        <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
          <NumberInput
            label={t('metadata.field.min_value')}
            description={t('metadata.desc.min_value')}
            value={draft.minValue ?? ''}
            disabled={disabled}
            allowDecimal={false}
            error={errorMessage('minValue')}
            onChange={(next) => updateDraft({ minValue: parseNullableNumber(next) })}
          />
          <NumberInput
            label={t('metadata.field.max_value')}
            description={t('metadata.desc.max_value')}
            value={draft.maxValue ?? ''}
            disabled={disabled}
            allowDecimal={false}
            error={errorMessage('maxValue')}
            onChange={(next) => updateDraft({ maxValue: parseNullableNumber(next) })}
          />
        </SimpleGrid>
      )
    }

    if (isMetadataOptionType(draft.type)) {
      return (
        <TagsInput
          label={t('metadata.field.options')}
          description={t('metadata.desc.options')}
          placeholder={t('metadata.placeholder.options')}
          value={draft.options}
          disabled={disabled}
          error={errorMessage('options')}
          onChange={(next) => updateDraft({ options: next })}
        />
      )
    }

    return null
  }

  const hasConstraints =
    !isBuiltin &&
    (isMetadataTextType(draft.type) || draft.type === UserMetadataFieldType.Number || isMetadataOptionType(draft.type))

  return (
    <Modal
      opened={opened}
      onClose={onClose}
      title={isEdit ? t('metadata.admin.edit') : t('metadata.admin.new')}
      size="50%"
      closeButtonProps={{ 'aria-label': t('common.modal.close') }}
    >
      <Stack gap="sm">
        <ScrollArea.Autosize mah="70vh" type="auto" offsetScrollbars scrollbarSize={4}>
          <Stack gap="sm" pr="xs">
            {isBuiltin && (
              <Text size="xs" c="dimmed">
                {t('metadata.admin.builtin_immutable')}
              </Text>
            )}
            <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="sm">
              <TextInput
                label={t('metadata.field.key')}
                description={t('metadata.admin.key_immutable')}
                value={draft.key}
                maxLength={MaxUserMetadataKeyLength}
                disabled={disabled || isEdit}
                error={errorMessage('key')}
                onChange={(event) => updateDraft({ key: event.currentTarget.value })}
              />
              <NumberInput
                label={t('metadata.field.order')}
                description={t('metadata.desc.order')}
                value={Number.isNaN(draft.order) ? '' : draft.order}
                disabled={disabled}
                allowDecimal={false}
                error={errorMessage('order')}
                onChange={(next) => updateDraft({ order: parseOrder(next) })}
              />
              <Select
                label={t('metadata.field.type')}
                data={typeOptions}
                value={draft.type}
                allowDeselect={false}
                disabled={disabled || isBuiltin}
                onChange={onTypeChange}
              />
              <TextInput
                label={t('metadata.field.display_name')}
                value={draft.displayName}
                maxLength={MaxUserMetadataDisplayNameLength}
                disabled={disabled}
                error={errorMessage('displayName')}
                onChange={(event) => updateDraft({ displayName: event.currentTarget.value })}
              />
            </SimpleGrid>

            <Divider label={t('metadata.field.flags')} labelPosition="left" />
            <Stack gap="xs">
              {!isBuiltin && (
                <Switch
                  checked={draft.required}
                  disabled={disabled}
                  classNames={{ root: misc.switchVerticalMiddle }}
                  label={SwitchLabel(t('metadata.field.required'), t('metadata.desc.required'))}
                  onChange={(event) => updateDraft({ required: event.currentTarget.checked })}
                />
              )}
              <Switch
                checked={draft.hidden}
                disabled={disabled}
                classNames={{ root: misc.switchVerticalMiddle }}
                label={SwitchLabel(t('metadata.field.hidden'), t('metadata.desc.hidden'))}
                onChange={(event) => updateDraft({ hidden: event.currentTarget.checked })}
              />
              {!isBuiltin && (
                <Switch
                  checked={draft.locked}
                  disabled={disabled}
                  classNames={{ root: misc.switchVerticalMiddle }}
                  label={SwitchLabel(t('metadata.field.locked'), t('metadata.desc.locked'))}
                  onChange={(event) => updateDraft({ locked: event.currentTarget.checked })}
                />
              )}
            </Stack>

            {hasConstraints && (
              <>
                <Divider label={t('metadata.field.constraints')} labelPosition="left" />
                {renderConstraints()}
              </>
            )}

            {!isBuiltin && renderDefaultValue()}
          </Stack>
        </ScrollArea.Autosize>

        <Group grow>
          <Button variant="outline" disabled={disabled} onClick={onClose}>
            {t('common.modal.cancel')}
          </Button>
          <Button loading={disabled} onClick={onSave}>
            {t('admin.button.save')}
          </Button>
        </Group>
      </Stack>
    </Modal>
  )
}
