import {
  Avatar,
  Box,
  Button,
  Center,
  Divider,
  Grid,
  Group,
  SimpleGrid,
  Stack,
  Textarea,
  TextInput,
  Title,
} from '@mantine/core'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { MaxStdNumberLength, MaxUserDataLength, MaxUserNameLength } from '@Utils/Limits'
import { ProfileContentProps } from './types'

export const ProfileContent: FC<ProfileContentProps> = ({
  user,
  profile,
  disabled,
  onProfileChange,
  onOpenDropzone,
  onOpenMailEdit,
  onOpenPasswordChange,
  onOpenPasskeys,
  onSaveProfile,
}) => {
  const { t } = useTranslation()

  return (
    <>
      <Title order={2}>{t('account.title.profile')}</Title>
      <Divider mt="xs" mb="md" />
      <Stack gap="md" m="auto">
        <Group wrap="nowrap">
          <TextInput
            label={t('account.label.username')}
            type="text"
            w="100%"
            maxLength={MaxUserNameLength}
            value={profile.userName ?? 'ctfer'}
            disabled={disabled}
            onChange={(event) => onProfileChange({ ...profile, userName: event.target.value })}
          />
          <Center>
            <Avatar alt="avatar" radius={40} size={80} src={user?.avatar} onClick={onOpenDropzone}>
              {user?.userName?.slice(0, 1) ?? 'U'}
            </Avatar>
          </Center>
        </Group>
        <SimpleGrid cols={2}>
          <TextInput
            label={t('account.label.email')}
            type="email"
            w="100%"
            value={user?.email ?? 'ctfer@gzti.me'}
            disabled
            readOnly
          />
          <TextInput
            label={t('account.label.phone')}
            type="tel"
            w="100%"
            value={profile.phone ?? ''}
            disabled={disabled}
            onChange={(event) => onProfileChange({ ...profile, phone: event.target.value })}
          />
          <TextInput
            label={t('account.label.student_id')}
            type="text"
            w="100%"
            maxLength={MaxStdNumberLength}
            value={profile.stdNumber ?? ''}
            disabled={disabled}
            onChange={(event) => onProfileChange({ ...profile, stdNumber: event.target.value })}
          />
          <TextInput
            label={t('account.label.real_name')}
            type="text"
            w="100%"
            maxLength={MaxUserDataLength}
            value={profile.realName ?? ''}
            disabled={disabled}
            onChange={(event) => onProfileChange({ ...profile, realName: event.target.value })}
          />
        </SimpleGrid>
        <Textarea
          label={t('account.label.bio')}
          value={profile.bio ?? t('account.placeholder.bio')}
          w="100%"
          disabled={disabled}
          autosize
          minRows={2}
          maxRows={4}
          maxLength={MaxUserDataLength}
          onChange={(event) => onProfileChange({ ...profile, bio: event.target.value })}
        />
        <Box m="auto" w="100%">
          <Grid grow>
            <Grid.Col span={4}>
              <Button fullWidth variant="outline" disabled={disabled} onClick={onOpenMailEdit}>
                {t('account.button.update_email')}
              </Button>
            </Grid.Col>
            <Grid.Col span={4}>
              <Button fullWidth variant="outline" disabled={disabled} onClick={onOpenPasswordChange}>
                {t('account.button.change_password')}
              </Button>
            </Grid.Col>
            <Grid.Col span={4}>
              <Button fullWidth disabled={disabled} onClick={onSaveProfile}>
                {t('account.button.save_profile')}
              </Button>
            </Grid.Col>
          </Grid>
          <Button fullWidth mt="sm" variant="light" onClick={onOpenPasskeys}>
            {t('account.passkey.title')}
          </Button>
        </Box>
      </Stack>
    </>
  )
}
