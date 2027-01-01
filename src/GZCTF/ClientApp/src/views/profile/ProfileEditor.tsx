import { Box, Divider, Group, Paper, SimpleGrid, Stack, Text, TextInput, Title } from '@mantine/core'
import { FC, useMemo } from 'react'
import { useTranslation } from 'react-i18next'
import { MetadataFieldsEditor } from '@Components/metadata/MetadataFieldsEditor'
import { MaxUserNameLength } from '@Utils/Limits'
import { getMetadataEditorValue, sortMetadataFields } from '@Utils/Metadata'
import pageClasses from '@Styles/Profile.module.css'
import { ProfileContentProps } from './types'

const sameValue = (left: unknown, right: unknown) => JSON.stringify(left) === JSON.stringify(right)

const ProfileEditor: FC<ProfileContentProps> = ({
  user,
  profile,
  metadataFields,
  disabled,
  metadataErrors,
  onProfileChange,
}) => {
  const { t } = useTranslation()
  const sortedFields = useMemo(() => sortMetadataFields(metadataFields), [metadataFields])
  const hasFields = sortedFields.length > 0

  const basicDirty =
    (profile.userName ?? '') !== (user?.userName ?? '') || (profile.phone ?? '') !== (user?.phone ?? '')

  const metadataDirty = useMemo(
    () =>
      hasFields &&
      sortedFields.some(
        (field) =>
          !sameValue(getMetadataEditorValue(field, profile.metadata), getMetadataEditorValue(field, user?.metadata))
      ),
    [hasFields, sortedFields, profile.metadata, user?.metadata]
  )

  const dirtyLabel = t('account.content.profile.unsaved')

  const unsavedDot = (dirty: boolean) =>
    dirty ? <span className={pageClasses.unsavedDot} role="img" aria-label={dirtyLabel} title={dirtyLabel} /> : null

  const basicForm = (
    <Stack gap="md">
      <SimpleGrid cols={{ base: 1, sm: 2 }} spacing="md">
        <TextInput
          label={t('account.label.username')}
          type="text"
          w="100%"
          maxLength={MaxUserNameLength}
          placeholder="ctfer"
          value={profile.userName ?? ''}
          disabled={disabled}
          onChange={(event) => onProfileChange({ ...profile, userName: event.target.value })}
        />
        <TextInput
          label={t('account.label.phone')}
          type="tel"
          w="100%"
          value={profile.phone ?? ''}
          disabled={disabled}
          onChange={(event) => onProfileChange({ ...profile, phone: event.target.value })}
        />
      </SimpleGrid>
    </Stack>
  )

  return (
    <Paper
      data-profile-editor
      data-fields={hasFields || undefined}
      shadow="sm"
      radius="lg"
      p={0}
      className={pageClasses.editorPanel}
    >
      <Box className={pageClasses.editorBody} data-profile-panel="content">
        <Box className={pageClasses.editorContent}>
          <Group gap={8} mb="md" wrap="wrap" align="center">
            <Title order={3} size="h4">
              {t('account.title.basic')}
            </Title>
            {unsavedDot(basicDirty)}
          </Group>
          {basicForm}
          {hasFields && (
            <>
              <Divider my="xl" />
              <Group gap={8} mb="md" wrap="wrap" align="center">
                <Title order={3} size="h4">
                  {t('metadata.section.title')}
                </Title>
                <span className={pageClasses.sectionCount}>
                  {t('metadata.section.count', { count: sortedFields.length })}
                </span>
                {unsavedDot(metadataDirty)}
              </Group>
              <MetadataFieldsEditor
                fields={metadataFields}
                metadata={profile.metadata ?? {}}
                onChange={(metadata) => onProfileChange({ ...profile, metadata })}
                mode="user"
                disabled={disabled}
                layout="grid"
                errors={metadataErrors}
              />
            </>
          )}
        </Box>
      </Box>
      {hasFields && (
        <Box data-profile-footer className={pageClasses.editorFooter}>
          <Text size="xs" c="dimmed">
            {t('metadata.section.footer_hint')}
          </Text>
        </Box>
      )}
    </Paper>
  )
}

export default ProfileEditor
