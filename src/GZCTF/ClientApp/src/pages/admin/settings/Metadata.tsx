import {
  ActionIcon,
  Badge,
  Box,
  Button,
  Code,
  Collapse,
  Divider,
  Group,
  Paper,
  ScrollArea,
  Stack,
  Table,
  Text,
  Title,
  Tooltip,
  UnstyledButton,
} from '@mantine/core'
import { showNotification } from '@mantine/notifications'
import {
  mdiCheck,
  mdiChevronDown,
  mdiChevronUp,
  mdiDeleteOutline,
  mdiEyeOffOutline,
  mdiLockOutline,
  mdiPencilOutline,
  mdiPlus,
} from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, ReactNode, useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ActionIconWithConfirm } from '@Components/ActionIconWithConfirm'
import { Empty } from '@Components/Empty'
import { MetadataFieldEditModal } from '@Components/admin/MetadataFieldEditModal'
import { WithSettingsTab } from '@Components/admin/WithSettingsTab'
import {
  getBuiltinMetadataFields,
  getCustomMetadataFields,
  getMetadataFieldType,
  isMetadataOptionType,
  isMetadataTextType,
  MetadataFieldTypeColors,
  MetadataFieldTypeI18nKeys,
  MetadataFieldTypeIcons,
} from '@Utils/Metadata'
import { showErrorMsg } from '@Utils/Shared'
import { useAdminMetadataFields, useRefreshMetadataFields } from '@Hooks/useMetadata'
import api, { UserMetadataField, UserMetadataFieldType } from '@Api'
import tableClasses from '@Styles/Table.module.css'

const Metadata: FC = () => {
  const { fields, isLoading, mutate } = useAdminMetadataFields()
  const refresh = useRefreshMetadataFields()
  const customFields = useMemo(() => getCustomMetadataFields(fields), [fields])
  const builtinFields = useMemo(() => getBuiltinMetadataFields(fields), [fields])

  const [modalOpened, setModalOpened] = useState(false)
  const [activeField, setActiveField] = useState<UserMetadataField | null>(null)
  const [customExpanded, setCustomExpanded] = useState(true)

  const { t } = useTranslation()

  const onRefresh = async () => {
    await Promise.all([refresh(), mutate()])
  }

  const onDelete = async (field: UserMetadataField) => {
    try {
      await api.metadata.metadataDelete(field.key)
      showNotification({
        color: 'teal',
        message: t('metadata.notification.deleted'),
        icon: <Icon path={mdiCheck} size={1} />,
      })
      await onRefresh()
    } catch (e) {
      showErrorMsg(e, t)
    }
  }

  const renderConstraints = (field: UserMetadataField): ReactNode => {
    const type = getMetadataFieldType(field)
    const constraints: { label: string; value: string; title: string }[] = []

    if (isMetadataTextType(type)) {
      if (field.maxLength !== null && field.maxLength !== undefined) {
        constraints.push({
          label: t('metadata.field.max_length'),
          value: String(field.maxLength),
          title: `${t('metadata.field.max_length')}: ${field.maxLength}`,
        })
      }
      if (field.pattern) {
        constraints.push({
          label: t('metadata.field.pattern'),
          value: field.pattern,
          title: `${t('metadata.field.pattern')}: ${field.pattern}`,
        })
      }
    }

    if (type === UserMetadataFieldType.Number) {
      const hasMin = field.minValue !== null && field.minValue !== undefined
      const hasMax = field.maxValue !== null && field.maxValue !== undefined
      if (hasMin || hasMax) {
        const label = t('metadata.field.range')
        const value =
          hasMin && hasMax
            ? `${field.minValue} ~ ${field.maxValue}`
            : hasMin
              ? `≥ ${field.minValue}`
              : `≤ ${field.maxValue}`
        constraints.push({ label, value, title: `${label}: ${value}` })
      }
    }

    if (isMetadataOptionType(type) && field.options && field.options.length > 0) {
      constraints.push({
        label: t('metadata.field.options'),
        value: String(field.options.length),
        title: `${t('metadata.field.options')}: ${field.options.join(', ')}`,
      })
    }

    if (constraints.length === 0) {
      return (
        <Text size="xs" c="dimmed">
          —
        </Text>
      )
    }

    return (
      <Stack gap={2}>
        {constraints.map((item) => (
          <Text key={item.label} size="xs" ff="monospace" truncate maw="18rem" title={item.title}>
            {`${item.label}: ${item.value}`}
          </Text>
        ))}
      </Stack>
    )
  }

  const renderFlags = (field: UserMetadataField): ReactNode => {
    const flags: ReactNode[] = []

    if (field.required) {
      flags.push(
        <Badge key="required" size="sm" variant="light" color="red">
          {t('metadata.field.required')}
        </Badge>
      )
    }
    if (field.hidden) {
      flags.push(
        <Badge
          key="hidden"
          size="sm"
          variant="light"
          color="gray"
          leftSection={<Icon path={mdiEyeOffOutline} size={0.65} />}
        >
          {t('metadata.field.hidden')}
        </Badge>
      )
    }
    if (field.locked) {
      flags.push(
        <Badge
          key="locked"
          size="sm"
          variant="light"
          color="orange"
          leftSection={<Icon path={mdiLockOutline} size={0.65} />}
        >
          {t('metadata.field.locked')}
        </Badge>
      )
    }

    if (flags.length === 0) {
      return (
        <Text size="xs" c="dimmed">
          —
        </Text>
      )
    }

    return (
      <Group gap={4} wrap="wrap">
        {flags}
      </Group>
    )
  }

  const renderFieldRow = (field: UserMetadataField, allowDelete: boolean) => {
    const type = getMetadataFieldType(field)
    return (
      <Table.Tr key={field.key}>
        <Table.Td>
          <Text size="sm" ff="monospace">
            {field.order ?? 0}
          </Text>
        </Table.Td>
        <Table.Td>
          <Text size="sm" fw="bold" truncate maw="16rem" title={field.displayName}>
            {field.displayName}
          </Text>
        </Table.Td>
        <Table.Td>
          <Code fz="xs" title={field.key}>
            {field.key}
          </Code>
        </Table.Td>
        <Table.Td>
          <Tooltip label={t(MetadataFieldTypeI18nKeys[type])} withArrow>
            <Badge
              size="sm"
              variant="light"
              color={MetadataFieldTypeColors[type]}
              leftSection={<Icon path={MetadataFieldTypeIcons[type]} size={0.7} />}
            >
              {t(MetadataFieldTypeI18nKeys[type])}
            </Badge>
          </Tooltip>
        </Table.Td>
        <Table.Td>{renderFlags(field)}</Table.Td>
        <Table.Td>{renderConstraints(field)}</Table.Td>
        <Table.Td align="right">
          <Group wrap="nowrap" gap="sm" justify="right">
            <ActionIcon
              color="blue"
              aria-label={t('metadata.admin.edit')}
              onClick={() => {
                setActiveField(field)
                setModalOpened(true)
              }}
            >
              <Icon path={mdiPencilOutline} size={1} />
            </ActionIcon>
            {allowDelete && (
              <ActionIconWithConfirm
                iconPath={mdiDeleteOutline}
                color="alert"
                ariaLabel={t('metadata.admin.delete')}
                message={t('metadata.admin.delete_confirm', {
                  name: field.displayName,
                })}
                onClick={() => onDelete(field)}
              />
            )}
          </Group>
        </Table.Td>
      </Table.Tr>
    )
  }

  const renderFieldTable = (fields: UserMetadataField[], allowDelete: boolean) => (
    <Table className={tableClasses.table}>
      <Table.Thead>
        <Table.Tr>
          <Table.Th>{t('metadata.field.order')}</Table.Th>
          <Table.Th>{t('metadata.field.display_name')}</Table.Th>
          <Table.Th>{t('metadata.field.key')}</Table.Th>
          <Table.Th>{t('metadata.field.type')}</Table.Th>
          <Table.Th>{t('metadata.field.flags')}</Table.Th>
          <Table.Th>{t('metadata.field.constraints')}</Table.Th>
          <Table.Th />
        </Table.Tr>
      </Table.Thead>
      <Table.Tbody>
        {fields.length === 0 ? (
          <Table.Tr>
            <Table.Td colSpan={7}>
              <Empty description={t('metadata.admin.empty')} />
            </Table.Td>
          </Table.Tr>
        ) : (
          fields.map((field) => renderFieldRow(field, allowDelete))
        )}
      </Table.Tbody>
    </Table>
  )

  return (
    <WithSettingsTab
      isLoading={isLoading}
      head={
        <>
          <Title order={2} lineClamp={1} title={t('metadata.admin.title')} style={{ flex: 1, minWidth: 0 }}>
            {t('metadata.admin.title')}
          </Title>
          <Button
            leftSection={<Icon path={mdiPlus} size={1} />}
            style={{ flexShrink: 0 }}
            onClick={() => {
              setActiveField(null)
              setModalOpened(true)
            }}
          >
            {t('metadata.admin.new')}
          </Button>
        </>
      }
    >
      <Paper shadow="md" p="xs" w="100%">
        <Text c="dimmed" size="sm" px="xs" pt={4} pb="xs">
          {t('metadata.admin.description')}
        </Text>
        <ScrollArea.Autosize mah="calc(100vh - 245px)" type="auto" offsetScrollbars scrollbarSize={4}>
          {builtinFields.length > 0 && (
            <Box>
              <Stack gap={2} px="xs" mb="xs">
                <Title order={3} size="h5">
                  {t('metadata.admin.builtin_title')}
                </Title>
                <Text size="xs" c="dimmed">
                  {t('metadata.admin.builtin_desc')}
                </Text>
              </Stack>
              {renderFieldTable(builtinFields, false)}
              <Divider my="md" />
            </Box>
          )}
          <Group justify="space-between" wrap="nowrap" px="xs" mb="xs" align="center">
            <UnstyledButton
              onClick={() => setCustomExpanded((prev) => !prev)}
              aria-expanded={customExpanded}
              aria-controls="metadata-custom-fields"
            >
              <Group gap="xs" wrap="nowrap" align="center">
                <Icon path={customExpanded ? mdiChevronUp : mdiChevronDown} size={1} />
                <Title order={3} size="h5">
                  {t('metadata.admin.custom_title')}
                </Title>
                <Text size="xs" c="dimmed">
                  {t('metadata.section.count', { count: customFields.length })}
                </Text>
              </Group>
            </UnstyledButton>
          </Group>
          <Collapse expanded={customExpanded} id="metadata-custom-fields">
            {renderFieldTable(customFields, true)}
          </Collapse>
        </ScrollArea.Autosize>
      </Paper>
      <MetadataFieldEditModal
        field={activeField}
        opened={modalOpened}
        onClose={() => setModalOpened(false)}
        onSaved={onRefresh}
      />
    </WithSettingsTab>
  )
}

export default Metadata
