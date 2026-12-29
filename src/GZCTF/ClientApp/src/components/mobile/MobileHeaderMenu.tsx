import { Burger, Menu, useMantineColorScheme } from '@mantine/core'
import {
  mdiAccountCircleOutline,
  mdiAccountGroupOutline,
  mdiCached,
  mdiLogout,
  mdiPalette,
  mdiWeatherNight,
  mdiWeatherSunny,
} from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useLocation } from 'react-router'
import { clearLocalCache } from '@Utils/Cache'
import { useLogOut, useUser } from '@Hooks/useUser'
import classes from '@Styles/MobileHeaderMenu.module.css'

const ICON_SIZE = 0.85

interface MobileHeaderMenuProps {
  onOpenColorModal: () => void
}

export const MobileHeaderMenu: FC<MobileHeaderMenuProps> = ({ onOpenColorModal }) => {
  const [opened, setOpened] = useState(false)
  const location = useLocation()
  const { colorScheme, toggleColorScheme } = useMantineColorScheme()
  const { user, error } = useUser()
  const logout = useLogOut()
  const { t } = useTranslation()

  return (
    <Menu
      shadow="md"
      opened={opened}
      onClose={() => setOpened(false)}
      width="min(19rem, calc(100vw - 1.5rem))"
      offset={13}
      position="bottom-end"
      classNames={{ item: classes.item }}
    >
      <Menu.Target>
        <Burger opened={opened} onClick={() => setOpened((o) => !o)} />
      </Menu.Target>
      <Menu.Dropdown>
        {user && !error ? (
          <>
            <Menu.Item
              component={Link}
              to="/teams"
              leftSection={<Icon path={mdiAccountGroupOutline} size={ICON_SIZE} />}
            >
              {t('common.tab.team')}
            </Menu.Item>
            <Menu.Item
              component={Link}
              to="/account/profile"
              leftSection={<Icon path={mdiAccountCircleOutline} size={ICON_SIZE} />}
            >
              {t('common.tab.account.profile')}
            </Menu.Item>
            <Menu.Item color="red" onClick={logout} leftSection={<Icon path={mdiLogout} size={ICON_SIZE} />}>
              {t('common.tab.account.logout')}
            </Menu.Item>
          </>
        ) : (
          <Menu.Item
            component={Link}
            to={`/account/login?from=${location.pathname}`}
            leftSection={<Icon path={mdiAccountCircleOutline} size={ICON_SIZE} />}
          >
            {t('common.tab.account.login')}
          </Menu.Item>
        )}
        <Menu.Divider />
        <Menu.Item
          leftSection={
            colorScheme === 'dark' ? (
              <Icon path={mdiWeatherSunny} size={ICON_SIZE} />
            ) : (
              <Icon path={mdiWeatherNight} size={ICON_SIZE} />
            )
          }
          fw={500}
          onClick={() => toggleColorScheme()}
        >
          {t('common.tab.theme.switch_to', {
            theme: colorScheme === 'dark' ? t('common.tab.theme.light') : t('common.tab.theme.dark'),
          })}
        </Menu.Item>
        <Menu.Item onClick={clearLocalCache} leftSection={<Icon path={mdiCached} size={ICON_SIZE} />}>
          {t('common.tab.account.clean_cache')}
        </Menu.Item>
        <Menu.Item onClick={onOpenColorModal} leftSection={<Icon path={mdiPalette} size={ICON_SIZE} />}>
          {t('common.content.color.title')}
        </Menu.Item>
      </Menu.Dropdown>
    </Menu>
  )
}
