import { Box, Button, Group, Image, Modal, Stack, Text, TextInput } from '@mantine/core'
import { Dropzone } from '@mantine/dropzone'
import { notifications, showNotification, updateNotification } from '@mantine/notifications'
import { mdiCheck, mdiClose } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, Suspense, lazy, useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { PageLoading } from '@Components/PageLoading'
import { PasskeyModal } from '@Components/PasskeyModal'
import { PasswordChangeModal } from '@Components/PasswordChangeModal'
import { WithNavBar } from '@Components/WithNavbar'
import {
  buildMetadataPayload,
  getMetadataEditorValue,
  getOwnRecordValue,
  isEmptyMetadataValue,
  sortMetadataFields,
} from '@Utils/Metadata'
import { IMAGE_MIME_TYPES, showErrorMsg, tryGetErrorMsg } from '@Utils/Shared'
import { useIsMobile } from '@Utils/ThemeOverride'
import { usePublicMetadataFields } from '@Hooks/useMetadata'
import { usePageTitle } from '@Hooks/usePageTitle'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import { useUser } from '@Hooks/useUser'
import api, { ProfileUpdateModel } from '@Api'
import misc from '@Styles/Misc.module.css'
import { ProfileContentProps } from './types'

const DesktopProfile = lazy(() => import('./DesktopProfile'))
const MobileProfile = lazy(() => import('./MobileProfile'))

const ProfilePage: FC = () => {
  const [dropzoneOpened, setDropzoneOpened] = useState(false)
  const { user, mutate } = useUser()
  const { fields: metadataFields } = usePublicMetadataFields()

  const [profile, setProfile] = useState<ProfileUpdateModel>({
    userName: user?.userName,
    phone: user?.phone,
    metadata: user?.metadata,
  })
  const [avatarFile, setAvatarFile] = useState<File | null>(null)

  const [disabled, setDisabled] = useState(false)

  const [mailEditOpened, setMailEditOpened] = useState(false)
  const [pwdChangeOpened, setPwdChangeOpened] = useState(false)
  const [passkeysOpened, setPasskeysOpened] = useState(false)

  const [email, setEmail] = useState('')
  const [metadataErrors, setMetadataErrors] = useState<Record<string, string>>({})

  // The desktop two-column layout starts at the md breakpoint (1024px).
  const isMobile = useIsMobile(1023)

  const { t } = useTranslation()

  usePageTitle(t('account.title.profile'))

  useSyncOnChange([user], () => {
    setProfile({
      userName: user?.userName,
      phone: user?.phone,
      metadata: user?.metadata,
    })
    setMetadataErrors({})
  })

  const onChangeAvatar = async () => {
    if (!avatarFile) return

    setDisabled(true)
    notifications.clean()
    showNotification({
      id: 'upload-avatar',
      color: 'orange',
      message: t('common.avatar.uploading'),
      loading: true,
      autoClose: false,
    })

    try {
      await api.account.accountAvatar({ file: avatarFile })
      updateNotification({
        id: 'upload-avatar',
        color: 'teal',
        message: t('common.avatar.uploaded'),
        icon: <Icon path={mdiCheck} size={1} />,
        autoClose: true,
        loading: false,
      })
      setDisabled(false)
      mutate()
      setAvatarFile(null)
    } catch (err) {
      updateNotification({
        id: 'upload-avatar',
        color: 'red',
        title: t('common.avatar.upload_failed'),
        message: tryGetErrorMsg(err, t),
        icon: <Icon path={mdiClose} size={1} />,
        autoClose: true,
        loading: false,
      })
    } finally {
      setDisabled(false)
      setDropzoneOpened(false)
    }
  }

  const handleProfileChange = (next: ProfileUpdateModel) => {
    setProfile(next)

    if (Object.keys(metadataErrors).length === 0) return

    const nextErrorEntries: [string, string][] = []
    for (const [key, message] of Object.entries(metadataErrors)) {
      const field = metadataFields.find((item) => item.key === key)
      if (field && isEmptyMetadataValue(getMetadataEditorValue(field, next.metadata))) {
        nextErrorEntries.push([key, message])
      }
    }
    setMetadataErrors(Object.fromEntries(nextErrorEntries))
  }

  const validateRequiredMetadata = () => {
    const missing = sortMetadataFields(metadataFields).filter(
      (field) =>
        !field.locked && field.required && isEmptyMetadataValue(getMetadataEditorValue(field, profile.metadata))
    )

    if (missing.length === 0) {
      setMetadataErrors({})
      return true
    }

    const errors = Object.fromEntries(
      missing.map((field) => [field.key, t('metadata.validation.required', { name: field.displayName })])
    )
    const first = missing[0]

    setMetadataErrors(errors)
    showNotification({
      color: 'red',
      message: getOwnRecordValue(errors, first.key) ?? '',
      icon: <Icon path={mdiClose} size={1} />,
    })

    requestAnimationFrame(() => {
      requestAnimationFrame(() => {
        const wrapper = document.querySelector(`[data-profile-page] [data-metadata-key="${CSS.escape(first.key)}"]`)
        const control = wrapper?.querySelector<HTMLElement>('input, textarea, select, [tabindex]')
        control?.focus({ preventScroll: true })
        wrapper?.scrollIntoView({ block: 'center', behavior: 'smooth' })
      })
    })

    return false
  }

  const onChangeProfile = async () => {
    if (!validateRequiredMetadata()) return

    setDisabled(true)

    try {
      const metadata =
        metadataFields.length > 0 ? buildMetadataPayload(metadataFields, profile.metadata, 'user') : undefined
      const payload: ProfileUpdateModel = { ...profile }
      if (metadata && Object.keys(metadata).length > 0) {
        payload.metadata = metadata
      } else {
        delete payload.metadata
      }

      await api.account.accountUpdate(payload)
      showNotification({
        color: 'teal',
        message: t('account.notification.profile.profile_updated'),
        icon: <Icon path={mdiCheck} size={1} />,
      })
      await mutate()
      setMetadataErrors({})
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  const onChangeEmail = async () => {
    if (!email) return

    try {
      const res = await api.account.accountChangeEmail({ newMail: email })
      if (res.data.data) {
        showNotification({
          color: 'teal',
          title: t('common.email.sent.title'),
          message: t('common.email.sent.message'),
          icon: <Icon path={mdiCheck} size={1} />,
        })
      } else {
        mutate({ ...user, email: email })
      }
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  const contentProps: ProfileContentProps = {
    user,
    profile,
    metadataFields,
    disabled,
    metadataErrors,
    onProfileChange: handleProfileChange,
    onOpenDropzone: () => setDropzoneOpened(true),
    onOpenMailEdit: () => setMailEditOpened(true),
    onOpenPasswordChange: () => setPwdChangeOpened(true),
    onOpenPasskeys: () => setPasskeysOpened(true),
    onSaveProfile: onChangeProfile,
  }

  return (
    <WithNavBar minWidth={0}>
      <Suspense fallback={<PageLoading />}>
        {isMobile ? <MobileProfile {...contentProps} /> : <DesktopProfile {...contentProps} />}
      </Suspense>

      <PasswordChangeModal
        opened={pwdChangeOpened}
        onClose={() => setPwdChangeOpened(false)}
        title={t('account.button.change_password')}
      />
      <PasskeyModal opened={passkeysOpened} onClose={() => setPasskeysOpened(false)} userId={user?.userId} />

      <Modal
        opened={mailEditOpened}
        onClose={() => setMailEditOpened(false)}
        title={t('account.button.update_email')}
        closeButtonProps={{ 'aria-label': t('common.modal.close') }}
      >
        <Stack>
          <Text>
            <Trans i18nKey="account.content.profile.update_email_note"></Trans>
          </Text>
          <TextInput
            required
            label={t('account.label.email_new')}
            type="email"
            w="100%"
            placeholder={user?.email ?? 'ctfer@gzti.me'}
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
          <Group justify="right">
            <Button
              variant="default"
              onClick={() => {
                setEmail(user?.email ?? '')
                setMailEditOpened(false)
              }}
            >
              {t('common.modal.cancel')}
            </Button>
            <Button color="orange" onClick={onChangeEmail}>
              {t('common.modal.confirm')}
            </Button>
          </Group>
        </Stack>
      </Modal>

      <Modal
        opened={dropzoneOpened}
        onClose={() => setDropzoneOpened(false)}
        title={t('account.button.update_avatar')}
        closeButtonProps={{ 'aria-label': t('common.modal.close') }}
      >
        <Dropzone
          onDrop={(files) => setAvatarFile(files[0])}
          onReject={() => {
            showNotification({
              color: 'red',
              title: t('common.error.file_invalid.title'),
              message: t('common.error.file_invalid.message'),
              icon: <Icon path={mdiClose} size={1} />,
            })
          }}
          m="0 auto 20px auto"
          miw={220}
          mih={220}
          maxSize={3 * 1024 * 1024}
          accept={IMAGE_MIME_TYPES}
        >
          <Group justify="center" gap="xl" mih={240} className={misc.noPointerEvents}>
            {avatarFile ? (
              <Image fit="contain" src={URL.createObjectURL(avatarFile)} alt="avatar" />
            ) : (
              <Box>
                <Text size="xl" inline>
                  {t('common.content.drop_zone.content', {
                    type: t('common.content.drop_zone.type.avatar'),
                  })}
                </Text>
                <Text size="sm" c="dimmed" inline mt={7}>
                  {t('common.content.drop_zone.limit')}
                </Text>
              </Box>
            )}
          </Group>
        </Dropzone>
        <Button fullWidth variant="outline" disabled={disabled} onClick={onChangeAvatar}>
          {t('common.avatar.save')}
        </Button>
      </Modal>
    </WithNavBar>
  )
}

export default ProfilePage
