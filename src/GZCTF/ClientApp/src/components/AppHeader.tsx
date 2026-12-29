import { ActionIcon, AppShell, Group, Menu } from '@mantine/core'
import { mdiTranslate } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useNavigate } from 'react-router'
import { LogoHeader } from '@Components/LogoHeader'
import { AppControlProps } from '@Components/WithNavbar'
import { MobileHeaderMenu } from '@Components/mobile/MobileHeaderMenu'
import { LanguageMap, SupportedLanguages, useLanguage } from '@Utils/I18n'
import { useIsMobile } from '@Utils/ThemeOverride'
import classes from '@Styles/AppHeader.module.css'

export const AppHeader: FC<AppControlProps> = ({ openColorModal }) => {
  const navigate = useNavigate()
  const isMobile = useIsMobile()

  const { setLanguage, supportedLanguages } = useLanguage()

  return (
    <AppShell.Header hidden={!isMobile} h={isMobile ? 60 : 0} className={classes.header}>
      <Group h="100%" p="0 1rem" justify="space-between" wrap="nowrap">
        <LogoHeader onClick={() => navigate('/')} logoSize="40px" gap="xs" />
        <Group justify="flex-end" wrap="nowrap" gap="xs">
          <Menu position="bottom-end" offset={24} width={160}>
            <Menu.Target>
              <ActionIcon className={classes.button} size="lg">
                <Icon path={mdiTranslate} size={0.9} />
              </ActionIcon>
            </Menu.Target>

            <Menu.Dropdown>
              {supportedLanguages.map((lang: SupportedLanguages) => (
                <Menu.Item key={lang} fw={500} onClick={() => setLanguage(lang)}>
                  {LanguageMap[lang] ?? lang}
                </Menu.Item>
              ))}
            </Menu.Dropdown>
          </Menu>
          <MobileHeaderMenu onOpenColorModal={openColorModal} />
        </Group>
      </Group>
    </AppShell.Header>
  )
}
