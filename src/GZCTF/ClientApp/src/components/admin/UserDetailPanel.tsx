import {
  ActionIcon,
  Avatar,
  Badge,
  Box,
  Button,
  Divider,
  Group,
  Radio,
  ScrollArea,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
  Tooltip,
} from '@mantine/core'
import { showNotification } from '@mantine/notifications'
import { mdiAccountCheckOutline, mdiAccountOffOutline, mdiCheck, mdiDeleteOutline, mdiLockReset } from '@mdi/js'
import { Icon } from '@mdi/react'
import dayjs from 'dayjs'
import { FC, useLayoutEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ActionIconWithConfirm } from '@Components/ActionIconWithConfirm'
import { RoleColorMap } from '@Components/admin/userRole'
import { MetadataFieldsEditor } from '@Components/metadata/MetadataFieldsEditor'
import { MaxUserNameLength } from '@Utils/Limits'
import { buildMetadataPayload, getCustomMetadataFields, MetadataValues } from '@Utils/Metadata'
import { showErrorMsg } from '@Utils/Shared'
import { useUser } from '@Hooks/useUser'
import api, { AdminUserInfoModel, Role, UserInfoModel, UserMetadataField } from '@Api'
import classes from '@Styles/Users.module.css'

interface UserDetailPanelProps {
  user: UserInfoModel
  /** All metadata fields, including hidden ones */
  metadataFields: UserMetadataField[]
  metadataLoading?: boolean
  disabled?: boolean
  onToggleActive: (user: UserInfoModel) => void
  onResetPassword: (user: UserInfoModel) => Promise<void>
  onDelete: (user: UserInfoModel) => Promise<void>
  onSaved: (user: UserInfoModel) => void
}

interface UserProfileDraft {
  userName: string
  role: Role
  email: string
  phone: string
  metadata: MetadataValues
}

type ProfileFieldKey = 'userName' | 'role' | 'email' | 'phone'

interface UserDetailState {
  userId: string | null
  source: UserInfoModel
  draft: UserProfileDraft
}

const toDraft = (user: UserInfoModel): UserProfileDraft => ({
  userName: user.userName ?? '',
  role: user.role ?? Role.User,
  email: user.email ?? '',
  phone: user.phone ?? '',
  metadata: user.metadata ?? {},
})

const createDetailState = (user: UserInfoModel): UserDetailState => ({
  userId: user.id ?? null,
  source: user,
  draft: toDraft(user),
})

const sameMetadataValue = (left: unknown, right: unknown) =>
  left === right || JSON.stringify(left) === JSON.stringify(right)

const hasMetadataKey = (metadata: MetadataValues, key: string) => Object.prototype.hasOwnProperty.call(metadata, key)

const getMetadataPendingPayload = (
  fields: UserMetadataField[],
  sourceMetadata: MetadataValues,
  draftMetadata: MetadataValues
): MetadataValues => {
  if (fields.length === 0) return {}

  const sourcePayload = buildMetadataPayload(fields, sourceMetadata, 'admin')
  const draftPayload = buildMetadataPayload(fields, draftMetadata, 'admin')
  const entries: [string, unknown][] = []
  for (const [key, value] of Object.entries(draftPayload)) {
    if (!hasMetadataKey(sourcePayload, key) || !sameMetadataValue(sourcePayload[key], value)) {
      entries.push([key, value])
    }
  }
  return Object.fromEntries(entries)
}

const mergeMetadataValues = (
  draft: MetadataValues,
  oldSource: MetadataValues,
  newSource: MetadataValues,
  fields: UserMetadataField[]
): MetadataValues => {
  const editedFieldKeys = getMetadataPendingPayload(fields, oldSource, draft)
  const fieldKeys = new Set(fields.map((field) => field.key))
  const keys = new Set([...Object.keys(newSource), ...Object.keys(draft), ...Object.keys(oldSource)])
  const entries: [string, unknown][] = []

  for (const key of keys) {
    if (fieldKeys.has(key)) {
      if (hasMetadataKey(editedFieldKeys, key)) {
        if (hasMetadataKey(draft, key)) entries.push([key, draft[key]])
      } else if (hasMetadataKey(newSource, key)) {
        entries.push([key, newSource[key]])
      }
      continue
    }

    const draftHas = hasMetadataKey(draft, key)
    const oldHas = hasMetadataKey(oldSource, key)
    const edited = draftHas !== oldHas || (draftHas && !sameMetadataValue(draft[key], oldSource[key]))
    if (edited) {
      if (draftHas) entries.push([key, draft[key]])
    } else if (hasMetadataKey(newSource, key)) {
      entries.push([key, newSource[key]])
    }
  }

  return Object.fromEntries(entries)
}

const mergeDetailState = (
  state: UserDetailState,
  user: UserInfoModel,
  fields: UserMetadataField[]
): UserDetailState => {
  const previousSource = toDraft(state.source)
  const source = toDraft(user)
  const draft: UserProfileDraft = {
    userName: state.draft.userName !== previousSource.userName ? state.draft.userName : source.userName,
    role: state.draft.role !== previousSource.role ? state.draft.role : source.role,
    email: state.draft.email !== previousSource.email ? state.draft.email : source.email,
    phone: state.draft.phone !== previousSource.phone ? state.draft.phone : source.phone,
    metadata: mergeMetadataValues(state.draft.metadata, previousSource.metadata, source.metadata, fields),
  }
  return { ...state, source: user, draft }
}

export const UserDetailPanel: FC<UserDetailPanelProps> = ({
  user,
  metadataFields,
  metadataLoading = false,
  disabled = false,
  onToggleActive,
  onResetPassword,
  onDelete,
  onSaved,
}) => {
  const { t } = useTranslation()
  const { user: self } = useUser()
  const [saving, setSaving] = useState(false)
  const detailViewport = useRef<HTMLDivElement>(null)
  const activeUserIdRef = useRef<string | null>(user.id ?? null)
  const [panel, setPanel] = useState<UserDetailState>(() => createDetailState(user))
  const customFields = useMemo(() => getCustomMetadataFields(metadataFields), [metadataFields])

  // Switching users keeps the panel (and its ScrollArea) mounted; reset the local draft
  // during render instead of remounting so the scrollbar does not flicker.
  const currentUserId = user.id ?? null
  let activePanel = panel
  if (panel.userId !== currentUserId) {
    activePanel = createDetailState(user)
    setPanel(activePanel)
  } else if (panel.source !== user) {
    // Same user refreshed: keep edited fields and update the rest.
    activePanel = mergeDetailState(panel, user, customFields)
    setPanel(activePanel)
  }
  const profile = activePanel.draft

  useLayoutEffect(() => {
    activeUserIdRef.current = user.id ?? null
    if (detailViewport.current) {
      detailViewport.current.scrollTop = 0
    }
  }, [user.id])

  const busy = disabled || saving
  const isSelf = Boolean(user.id && self?.userId === user.id)
  const role = user.role ?? Role.User
  const isActive = Boolean(user.emailConfirmed)
  const activeActionLabel = isActive ? t('admin.button.users.deactivate') : t('admin.label.users.active')

  const updateProfileField = <K extends ProfileFieldKey>(field: K, value: UserProfileDraft[K]) => {
    setPanel((prev) => {
      if (prev.draft[field] === value) return prev
      return { ...prev, draft: { ...prev.draft, [field]: value } }
    })
  }

  const updateMetadata = (metadata: MetadataValues) =>
    setPanel((prev) => ({ ...prev, draft: { ...prev.draft, metadata } }))

  const resetDraft = () => setPanel(createDetailState(user))

  const pending = useMemo(() => {
    const source = toDraft(user)
    const fields: Record<ProfileFieldKey, boolean> = {
      userName: source.userName !== profile.userName,
      role: source.role !== profile.role,
      email: source.email !== profile.email,
      phone: source.phone !== profile.phone,
    }
    const metadata = getMetadataPendingPayload(customFields, source.metadata, profile.metadata)
    return {
      metadata,
      dirty: fields.userName || fields.role || fields.email || fields.phone || Object.keys(metadata).length > 0,
    }
  }, [user, profile, customFields])
  const dirty = pending.dirty

  const onChangeProfile = async () => {
    if (!user.id) return
    const savedUserId = user.id

    setSaving(true)

    try {
      const metadata =
        metadataLoading || customFields.length === 0 || Object.keys(pending.metadata).length === 0
          ? undefined
          : pending.metadata
      const body: AdminUserInfoModel = {
        userName: profile.userName,
        role: profile.role,
        email: profile.email,
        phone: profile.phone,
        // Changing the email resets the confirmation state on the server, so keep the current one.
        emailConfirmed: user.emailConfirmed ?? undefined,
        metadata,
      }

      await api.admin.adminUpdateUserInfo(savedUserId, body)
      showNotification({
        color: 'teal',
        message: t('admin.notification.users.updated'),
        icon: <Icon path={mdiCheck} size={1} />,
      })

      // Merge submitted metadata changes into the current user's keys.
      const savedMetadata = metadata
        ? Object.fromEntries([...Object.entries(user.metadata ?? {}), ...Object.entries(metadata)])
        : user.metadata
      onSaved({
        ...user,
        userName: profile.userName,
        role: profile.role,
        email: profile.email,
        phone: profile.phone,
        metadata: savedMetadata,
      })
      // If the admin switched users while the save was in flight, keep the new user's draft untouched.
      if (activeUserIdRef.current === savedUserId) {
        setPanel((prev) =>
          prev.userId === savedUserId
            ? {
                ...prev,
                draft: { ...prev.draft, metadata: savedMetadata ?? {} },
              }
            : prev
        )
      }
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <div className={classes.detailHeader} data-user-detail={user.id ?? undefined}>
        <div className={classes.detailIdentity}>
          <Avatar size={48} radius="xl" src={user.avatar} alt="">
            {user.userName?.slice(0, 1) ?? 'U'}
          </Avatar>
          <div className={classes.detailIdentityText}>
            <div className={classes.detailNameLine}>
              <Text
                size="lg"
                fw={700}
                ff="monospace"
                truncate
                className={classes.detailName}
                title={user.userName ?? undefined}
              >
                {user.userName}
              </Text>
              <Badge size="sm" variant="light" color={RoleColorMap.get(role)} className={classes.roleBadge}>
                {role}
              </Badge>
            </div>
            <Text size="xs" c="dimmed" truncate title={user.email ?? undefined}>
              {user.email || t('admin.placeholder.empty')}
            </Text>
            <div className={classes.detailMetaLine} data-detail-info>
              <span className={classes.detailMetaLabel}>{t('admin.label.users.last_visit')}</span>
              <span className={classes.detailMetaValue}>
                {user.lastVisitedUtc ? dayjs(user.lastVisitedUtc).format('YYYY-MM-DD HH:mm:ss') : '—'}
              </span>
              <span className={classes.detailMetaSep} aria-hidden>
                ·
              </span>
              <span className={classes.detailMetaLabel}>{t('common.label.ip')}</span>
              <span className={classes.detailMetaValue}>{user.ip || '—'}</span>
            </div>
          </div>
        </div>
        <div className={classes.detailActions}>
          <Tooltip label={activeActionLabel} withArrow>
            <ActionIcon
              variant={isActive ? 'subtle' : 'transparent'}
              color={isActive ? 'alert' : undefined}
              disabled={busy}
              onClick={() => onToggleActive(user)}
              aria-label={activeActionLabel}
            >
              <Icon
                path={isActive ? mdiAccountOffOutline : mdiAccountCheckOutline}
                size={1}
                color={isActive ? 'var(--mantine-color-alert-5)' : 'currentColor'}
              />
            </ActionIcon>
          </Tooltip>
          <ActionIconWithConfirm
            iconPath={mdiLockReset}
            color="orange"
            ariaLabel={t('admin.content.users.reset.title', { name: user.userName })}
            message={t('admin.content.users.reset.message', { name: user.userName })}
            disabled={busy}
            onClick={() => onResetPassword(user)}
          />
          <ActionIconWithConfirm
            iconPath={mdiDeleteOutline}
            color="alert"
            ariaLabel={t('admin.content.users.delete', { name: user.userName })}
            message={t('admin.content.users.delete', { name: user.userName })}
            disabled={busy || isSelf}
            onClick={() => onDelete(user)}
          />
        </div>
      </div>
      <div className={classes.detailBody}>
        <ScrollArea h="100%" type="auto" scrollbarSize={8} offsetScrollbars viewportRef={detailViewport}>
          <div className={classes.detailBodyInner}>
            <Stack gap="md">
              <Box>
                <Divider label={t('account.title.basic')} labelPosition="left" mb={10} />
                <Stack gap="md">
                  <TextInput
                    label={t('account.label.username')}
                    type="text"
                    w="100%"
                    maxLength={MaxUserNameLength}
                    placeholder="ctfer"
                    value={profile.userName}
                    disabled={busy}
                    onChange={(event) => {
                      updateProfileField('userName', event.currentTarget.value)
                    }}
                  />
                  <Radio.Group
                    label={t('admin.label.users.role')}
                    value={profile.role}
                    onChange={(value) => updateProfileField('role', value as Role)}
                  >
                    <Group grow mt="xs">
                      {Object.keys(Role).map((role) => (
                        <Radio
                          key={role}
                          value={role}
                          label={
                            <Text size="sm" fw="bold">
                              {role}
                            </Text>
                          }
                          color={RoleColorMap.get(role as Role)}
                          disabled={busy || isSelf}
                        />
                      ))}
                    </Group>
                  </Radio.Group>
                  <SimpleGrid cols={{ base: 1, sm: 2 }}>
                    <TextInput
                      label={t('account.label.email')}
                      type="email"
                      w="100%"
                      placeholder="ctfer@gzti.me"
                      value={profile.email}
                      disabled={busy}
                      onChange={(event) => {
                        updateProfileField('email', event.currentTarget.value)
                      }}
                    />
                    <TextInput
                      label={t('account.label.phone')}
                      type="tel"
                      w="100%"
                      value={profile.phone}
                      disabled={busy}
                      onChange={(event) => {
                        updateProfileField('phone', event.currentTarget.value)
                      }}
                    />
                  </SimpleGrid>
                </Stack>
              </Box>
              {customFields.length > 0 && (
                <Box>
                  <Divider label={t('metadata.section.title')} labelPosition="left" mb={10} />
                  <MetadataFieldsEditor
                    fields={customFields}
                    metadata={profile.metadata}
                    onChange={updateMetadata}
                    mode="admin"
                    layout="grid"
                    disabled={busy}
                  />
                </Box>
              )}
            </Stack>
          </div>
        </ScrollArea>
      </div>
      <div className={classes.detailFooter}>
        <Text size="xs" c="orange">
          {dirty ? t('admin.content.users.unsaved') : ''}
        </Text>
        <Group gap="sm" wrap="nowrap">
          <Button
            variant="default"
            disabled={busy || !dirty}
            onClick={resetDraft}
            aria-label={t('admin.button.users.discard')}
          >
            {t('admin.button.users.discard')}
          </Button>
          <Button loading={saving} disabled={busy || !dirty} onClick={onChangeProfile}>
            {t('admin.button.save')}
          </Button>
        </Group>
      </div>
    </>
  )
}
