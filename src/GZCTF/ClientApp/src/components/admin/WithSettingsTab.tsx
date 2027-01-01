import { Group, GroupProps, LoadingOverlay, Stack, Tabs } from '@mantine/core'
import {
  mdiAccountCogOutline,
  mdiAccountDetailsOutline,
  mdiPackageVariantClosed,
  mdiViewDashboardOutline,
} from '@mdi/js'
import { Icon } from '@mdi/react'
import React, { FC, useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { useLocation, useNavigate } from 'react-router'
import { AdminPage } from '@Components/admin/AdminPage'
import { DEFAULT_LOADING_OVERLAY } from '@Utils/Shared'
import { OnceSWRConfig, useConfig } from '@Hooks/useConfig'
import api, { ClientConfig, ConfigEditModel } from '@Api'
import classes from '@Styles/Settings.module.css'

/**
 * The server keeps the public client config in a memory cache that is not invalidated
 * when configurations are saved, so the authoritative admin config is merged into the
 * client config cache and the server-derived fields are reconciled after it expires.
 */
const CLIENT_CONFIG_RECONCILE_DELAY = 5500

const getClientConfigPatch = (configs: ConfigEditModel, current?: ClientConfig): Partial<ClientConfig> => {
  const patch: Partial<ClientConfig> = {}
  const global = configs.globalConfig
  if (global) {
    if (global.title !== undefined && global.title !== current?.title) patch.title = global.title
    if (global.slogan !== undefined && global.slogan !== current?.slogan) patch.slogan = global.slogan
    const footerInfo = global.footerInfo ?? null
    if (footerInfo !== (current?.footerInfo ?? null)) patch.footerInfo = footerInfo
    const customTheme = global.customTheme ?? null
    if (customTheme !== (current?.customTheme ?? null)) patch.customTheme = customTheme
    const logoUrl = global.logoHash ? `/assets/${global.logoHash}/logo` : null
    if (logoUrl !== (current?.logoUrl ?? null)) patch.logoUrl = logoUrl
  }
  const container = configs.containerPolicy
  if (container) {
    if (container.defaultLifetime !== undefined && container.defaultLifetime !== current?.defaultLifetime)
      patch.defaultLifetime = container.defaultLifetime
    if (container.extensionDuration !== undefined && container.extensionDuration !== current?.extensionDuration)
      patch.extensionDuration = container.extensionDuration
    if (container.renewalWindow !== undefined && container.renewalWindow !== current?.renewalWindow)
      patch.renewalWindow = container.renewalWindow
  }
  return patch
}

export interface SettingsTabProps extends React.PropsWithChildren {
  head?: React.ReactNode
  headProps?: GroupProps
  isLoading?: boolean
}

export const WithSettingsTab: FC<SettingsTabProps> = ({ children, isLoading, head, headProps }) => {
  const navigate = useNavigate()
  const location = useLocation()
  const { t } = useTranslation()
  const { data: configs } = api.admin.useAdminGetConfigs(OnceSWRConfig)
  const { config: clientConfig, mutate: mutateConfig } = useConfig()

  useEffect(() => {
    if (!configs) return
    const patch = getClientConfigPatch(configs, clientConfig)
    if (Object.keys(patch).length === 0) return
    void mutateConfig((prev) => ({ ...(prev ?? clientConfig), ...patch }), { revalidate: false })
  }, [configs, clientConfig, mutateConfig])

  const apiEncryption = configs?.globalConfig?.apiEncryption ?? false
  const hasPublicKey = Boolean(clientConfig?.apiPublicKey)

  useEffect(() => {
    if (!configs || apiEncryption === hasPublicKey) return
    const timer = window.setTimeout(() => {
      void mutateConfig()
    }, CLIENT_CONFIG_RECONCILE_DELAY)
    return () => window.clearTimeout(timer)
  }, [configs, apiEncryption, hasPublicKey, mutateConfig])

  const pages = [
    { icon: mdiViewDashboardOutline, title: t('admin.content.settings.platform.title'), path: 'platform' },
    { icon: mdiAccountCogOutline, title: t('admin.content.settings.account.title'), path: 'account' },
    { icon: mdiPackageVariantClosed, title: t('admin.content.settings.container.title'), path: 'container' },
    { icon: mdiAccountDetailsOutline, title: t('metadata.admin.title'), path: 'metadata' },
  ]

  const getTab = (path: string) => pages.find((page) => path.includes(page.path))
  const activeTab = getTab(location.pathname)?.path ?? pages[0].path

  return (
    <AdminPage head={head} headProps={headProps}>
      <Group wrap="nowrap" justify="space-between" align="flex-start" w="100%" pb="xl">
        <Tabs
          orientation="vertical"
          value={activeTab}
          onChange={(value) => value && navigate(`/admin/settings/${value}`)}
          classNames={{
            root: classes.sideTabs,
            list: classes.sideTabs,
            tab: classes.sideTab,
            tabLabel: classes.sideTabLabel,
          }}
        >
          <Tabs.List>
            {pages.map((page) => (
              <Tabs.Tab key={page.path} leftSection={<Icon path={page.icon} size={1} />} value={page.path}>
                {page.title}
              </Tabs.Tab>
            ))}
          </Tabs.List>
        </Tabs>
        <Stack w="calc(100% - 12.5rem)" pos="relative">
          <LoadingOverlay visible={isLoading ?? false} overlayProps={DEFAULT_LOADING_OVERLAY} />
          {children}
        </Stack>
      </Group>
    </AdminPage>
  )
}
