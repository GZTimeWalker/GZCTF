import {
  ActionIcon,
  Avatar,
  Badge,
  Box,
  Divider,
  Group,
  Menu,
  Paper,
  Stack,
  Text,
  ThemeIcon,
  Title,
  UnstyledButton,
} from '@mantine/core'
import {
  mdiCameraOutline,
  mdiChevronRight,
  mdiDotsVertical,
  mdiEmailOutline,
  mdiKeyOutline,
  mdiLockReset,
} from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, Fragment } from 'react'
import { useTranslation } from 'react-i18next'
import pageClasses from '@Styles/Profile.module.css'
import { ProfileContentProps } from './types'

interface ProfileIdentityCardProps extends ProfileContentProps {
  compact?: boolean
}

export const ProfileIdentityCard: FC<ProfileIdentityCardProps> = ({
  user,
  disabled,
  avatarSize = 64,
  compact = false,
  onOpenDropzone,
  onOpenMailEdit,
  onOpenPasswordChange,
  onOpenPasskeys,
}) => {
  const { t } = useTranslation()
  const emailSegments = (user?.email ?? '').split(/(?=[@._-])/).filter(Boolean)

  const actions = [
    { key: 'email', icon: mdiEmailOutline, label: t('account.button.update_email'), onClick: onOpenMailEdit },
    {
      key: 'password',
      icon: mdiLockReset,
      label: t('account.button.change_password'),
      onClick: onOpenPasswordChange,
    },
    { key: 'passkey', icon: mdiKeyOutline, label: t('account.passkey.title'), onClick: onOpenPasskeys },
  ]

  const identity = (
    <Box className={pageClasses.identityText}>
      <Group gap="xs" wrap="wrap" justify={compact ? 'flex-start' : 'center'}>
        <Title order={3} size={compact ? 'h4' : 'h3'} className={pageClasses.userName}>
          {user?.userName ?? 'ctfer'}
        </Title>
        {user?.role && (
          <Badge variant="light" size="sm">
            {user.role}
          </Badge>
        )}
      </Group>
      {user?.email && (
        <Text size="xs" c="dimmed" mt={2} title={user.email} className={pageClasses.email}>
          {emailSegments.map((segment, index) => (
            <Fragment key={index}>
              {index > 0 && <wbr />}
              {segment}
            </Fragment>
          ))}
        </Text>
      )}
    </Box>
  )

  const avatar = (
    <UnstyledButton
      className={pageClasses.avatarButton}
      aria-label={t('account.button.update_avatar')}
      disabled={disabled}
      onClick={onOpenDropzone}
    >
      <Avatar alt="" radius="lg" size={avatarSize} src={user?.avatar}>
        {user?.userName?.slice(0, 1) ?? 'U'}
      </Avatar>
      <ThemeIcon className={pageClasses.avatarBadge} size="sm" radius="xl" aria-hidden>
        <Icon path={mdiCameraOutline} size={0.6} />
      </ThemeIcon>
    </UnstyledButton>
  )

  if (compact) {
    return (
      <Paper data-profile-identity shadow="sm" radius="lg" p="sm" className={pageClasses.identityCardCompact}>
        <Group gap="sm" wrap="nowrap" align="center">
          {avatar}
          {identity}
          <Menu
            position="bottom-end"
            withinPortal
            shadow="md"
            classNames={{ dropdown: pageClasses.accountMenuDropdown }}
          >
            <Menu.Target>
              <ActionIcon
                variant="default"
                size="lg"
                aria-label={t('account.title.account')}
                disabled={disabled}
                className={pageClasses.accountMenuButton}
              >
                <Icon path={mdiDotsVertical} size={0.8} />
              </ActionIcon>
            </Menu.Target>
            <Menu.Dropdown>
              {actions.map((action) => (
                <Menu.Item
                  key={action.key}
                  leftSection={<Icon path={action.icon} size={0.8} />}
                  onClick={action.onClick}
                >
                  {action.label}
                </Menu.Item>
              ))}
            </Menu.Dropdown>
          </Menu>
        </Group>
      </Paper>
    )
  }

  return (
    <Paper data-profile-identity shadow="sm" radius="lg" p="lg" className={pageClasses.identityCard}>
      <Stack gap="md" align="center" className={pageClasses.identityInner}>
        <Box data-identity-hero className={pageClasses.identityHero}>
          {avatar}
          {identity}
        </Box>
        <Box className={pageClasses.identityActions}>
          <Divider w="100%" mb="md" />
          <Stack gap={4} w="100%">
            {actions.map((action) => (
              <UnstyledButton
                key={action.key}
                className={pageClasses.accountAction}
                disabled={disabled}
                onClick={action.onClick}
              >
                <Group gap="sm" wrap="nowrap" className={pageClasses.accountActionMain}>
                  <Icon path={action.icon} size={0.85} />
                  <Text size="sm" fw={500} className={pageClasses.accountActionLabel}>
                    {action.label}
                  </Text>
                </Group>
                <Icon path={mdiChevronRight} size={0.75} className={pageClasses.accountActionChevron} />
              </UnstyledButton>
            ))}
          </Stack>
        </Box>
      </Stack>
    </Paper>
  )
}
