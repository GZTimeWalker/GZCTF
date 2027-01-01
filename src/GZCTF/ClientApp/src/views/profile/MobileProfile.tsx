import { Box, Container, Group, Title } from '@mantine/core'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import pageClasses from '@Styles/Profile.module.css'
import ProfileEditor from './ProfileEditor'
import { ProfileIdentityCard } from './ProfileIdentityCard'
import { ProfileSaveButton } from './ProfileSaveButton'
import { ProfileContentProps } from './types'

const MobileProfile: FC<ProfileContentProps> = (props) => {
  const { t } = useTranslation()

  return (
    <Box data-profile-page className={pageClasses.page}>
      <Container size="xl" px={0} className={pageClasses.frame}>
        <Group justify="space-between" align="center" wrap="nowrap" gap="md" className={pageClasses.header}>
          <Title order={2} className={pageClasses.title}>
            {t('account.title.profile')}
          </Title>
          <ProfileSaveButton disabled={props.disabled} onSaveProfile={props.onSaveProfile} />
        </Group>
        <Box className={pageClasses.mobileBody}>
          <ProfileIdentityCard {...props} avatarSize={48} compact />
          <Box className={pageClasses.mobileEditor}>
            <ProfileEditor {...props} />
          </Box>
        </Box>
      </Container>
    </Box>
  )
}

export default MobileProfile
