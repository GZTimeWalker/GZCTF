import { Button } from '@mantine/core'
import { mdiContentSaveOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import pageClasses from '@Styles/Profile.module.css'

interface ProfileSaveButtonProps {
  disabled: boolean
  onSaveProfile: () => void
}

const labelStyles = { whiteSpace: 'normal' as const, lineHeight: 1.2 }

export const ProfileSaveButton: FC<ProfileSaveButtonProps> = ({ disabled, onSaveProfile }) => {
  const { t } = useTranslation()

  return (
    <Button
      data-profile-save
      size="sm"
      leftSection={<Icon path={mdiContentSaveOutline} size={0.9} />}
      disabled={disabled}
      className={pageClasses.saveButton}
      styles={{ label: labelStyles }}
      onClick={onSaveProfile}
    >
      {t('account.button.save_profile')}
    </Button>
  )
}
