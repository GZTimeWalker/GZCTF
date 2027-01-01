import { generateColors } from '@mantine/colors-generator'
import {
  ActionIcon,
  Button,
  ColorInput,
  FileInput,
  Grid,
  Group,
  InputBase,
  Paper,
  Stack,
  Switch,
  Text,
  TextInput,
  Title,
  Tooltip,
  useMantineTheme,
} from '@mantine/core'
import { mdiContentSaveOutline, mdiRestore } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ColorPreview } from '@Components/ColorPreview'
import { LogoBox } from '@Components/LogoBox'
import { SwitchLabel } from '@Components/admin/SwitchLabel'
import { WithSettingsTab } from '@Components/admin/WithSettingsTab'
import { webCryptoAvailable } from '@Utils/Crypto'
import { IMAGE_MIME_TYPES, showErrorMsg } from '@Utils/Shared'
import { OnceSWRConfig } from '@Hooks/useConfig'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import api, { GlobalConfig } from '@Api'
import misc from '@Styles/Misc.module.css'
import settingsClasses from '@Styles/Settings.module.css'

const PlatformSettings: FC = () => {
  const { data: configs, mutate } = api.admin.useAdminGetConfigs(OnceSWRConfig)

  const [disabled, setDisabled] = useState(false)
  const [saving, setSaving] = useState(false)
  const [globalConfig, setGlobalConfig] = useState<GlobalConfig | null | undefined>(configs?.globalConfig)
  const [color, setColor] = useState<string | undefined | null>(configs?.globalConfig?.customTheme)
  const [logoFile, setLogoFile] = useState<File | null>(null)

  const { t } = useTranslation()
  const theme = useMantineTheme()

  useSyncOnChange([configs], () => {
    if (configs) {
      setGlobalConfig(configs.globalConfig)
      setColor(configs.globalConfig?.customTheme)
    }
  })

  const updateConfig = async () => {
    setDisabled(true)
    setSaving(true)

    try {
      const validColor = color && /^#[0-9A-F]{6}$/i.test(color) ? color : ''
      const currentColor = globalConfig?.customTheme ?? ''
      const nextGlobalConfig: GlobalConfig = {
        ...globalConfig,
        customTheme: validColor === currentColor ? (globalConfig?.customTheme ?? null) : validColor,
      }

      await api.admin.adminUpdateConfigs({ globalConfig: nextGlobalConfig })

      if (logoFile) {
        await api.admin.adminUpdateLogo({ file: logoFile })
      }

      await mutate((prev) => (prev ? { ...prev, globalConfig: nextGlobalConfig } : prev), { revalidate: false })
      await mutate()
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
      setSaving(false)
    }
  }

  const onResetLogo = async () => {
    setDisabled(true)
    setLogoFile(null)

    try {
      await api.admin.adminResetLogo()
      await mutate(
        (prev) =>
          prev ? { ...prev, globalConfig: { ...(prev.globalConfig ?? {}), logoHash: '', faviconHash: '' } } : prev,
        { revalidate: false }
      )
      await mutate()
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  const colors = color && /^#[0-9A-F]{6}$/i.test(color) ? generateColors(color) : theme.colors.brand

  return (
    <WithSettingsTab
      isLoading={!configs}
      head={
        <>
          <Title
            order={2}
            lineClamp={1}
            title={t('admin.content.settings.platform.title')}
            style={{ flex: 1, minWidth: 0 }}
          >
            {t('admin.content.settings.platform.title')}
          </Title>
          <Button
            style={{ flexShrink: 0 }}
            leftSection={<Icon path={mdiContentSaveOutline} size={1} />}
            loading={saving}
            disabled={!configs || disabled}
            onClick={updateConfig}
          >
            {t('admin.button.save')}
          </Button>
        </>
      }
    >
      <Paper shadow="md" p="md" w="100%">
        <Grid columns={4} align="center">
          <Grid.Col span={{ base: 2, xl: 1 }}>
            <TextInput
              label={t('admin.content.settings.platform.name.label')}
              description={t('admin.content.settings.platform.name.description')}
              placeholder="GZ"
              disabled={disabled}
              value={globalConfig?.title ?? ''}
              onChange={(e) => {
                setGlobalConfig({ ...globalConfig, title: e.currentTarget.value })
              }}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 2, xl: 1 }}>
            <TextInput
              label={t('admin.content.settings.platform.slogan.label')}
              description={t('admin.content.settings.platform.slogan.description')}
              placeholder="Hack for fun not for profit"
              disabled={disabled}
              value={globalConfig?.slogan ?? ''}
              onChange={(e) => {
                setGlobalConfig({ ...globalConfig, slogan: e.currentTarget.value })
              }}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 2, xl: 1 }}>
            <FileInput
              size="sm"
              label={t('admin.content.settings.platform.logo.label')}
              description={t('admin.content.settings.platform.logo.description')}
              placeholder={
                globalConfig?.faviconHash
                  ? t('admin.placeholder.settings.logo.custom')
                  : t('admin.placeholder.settings.logo.default')
              }
              disabled={disabled}
              accept={IMAGE_MIME_TYPES.join(',')}
              value={logoFile}
              onChange={setLogoFile}
              rightSection={
                <Tooltip label={t('common.button.reset')}>
                  <ActionIcon onClick={onResetLogo}>
                    <Icon path={mdiRestore} size={0.85} />
                  </ActionIcon>
                </Tooltip>
              }
            />
          </Grid.Col>
          <Grid.Col span={{ base: 2, xl: 1 }}>
            <Group gap="xs" align="flex-end" justify="center">
              {[20, 40, 60, 80].map((size) => (
                <Stack align="center" justify="space-between" gap={0} key={size}>
                  <LogoBox size={size} url={logoFile ? URL.createObjectURL(logoFile) : undefined} />
                  <Text fw="bold" ta="center" size="xs">
                    {size}px
                  </Text>
                </Stack>
              ))}
            </Group>
          </Grid.Col>
          <Grid.Col span={{ base: 4, xl: 2 }}>
            <TextInput
              label={t('admin.content.settings.platform.description.label')}
              description={t('admin.content.settings.platform.description.description')}
              placeholder="GZ::CTF is an open source CTF platform"
              disabled={disabled}
              value={globalConfig?.description ?? ''}
              onChange={(e) => {
                setGlobalConfig({ ...globalConfig, description: e.currentTarget.value })
              }}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 2, xl: 1 }}>
            <ColorInput
              size="sm"
              label={t('admin.content.settings.platform.color.label')}
              description={t('admin.content.settings.platform.color.description')}
              placeholder={t('common.content.color.custom.placeholder')}
              disabled={disabled}
              value={color ?? ''}
              onChange={setColor}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 2, xl: 1 }}>
            <InputBase
              label={t('admin.content.settings.platform.color_palette.label')}
              description={t('admin.content.settings.platform.color_palette.description')}
              h="100%"
              variant="unstyled"
              component={ColorPreview}
              colors={colors}
              displayColorsInfo={false}
              classNames={{
                input: `${misc.flex} ${settingsClasses.palette}`,
              }}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 4, xl: 3 }}>
            <TextInput
              label={t('admin.content.settings.platform.footer.label')}
              description={t('admin.content.settings.platform.footer.description')}
              placeholder={t('admin.placeholder.settings.footer')}
              disabled={disabled}
              value={globalConfig?.footerInfo ?? ''}
              onChange={(e) => {
                setGlobalConfig({ ...globalConfig, footerInfo: e.currentTarget.value })
              }}
            />
          </Grid.Col>
          <Grid.Col span={{ base: 4, xl: 1 }} className={misc.alignCenter}>
            <Switch
              checked={globalConfig?.apiEncryption ?? false}
              disabled={disabled || !webCryptoAvailable}
              readOnly
              label={SwitchLabel(
                t('admin.content.settings.platform.api_encryption.label'),
                t('admin.content.settings.platform.api_encryption.description'),
                webCryptoAvailable ? null : t('admin.content.settings.platform.api_encryption.not_available')
              )}
              onChange={(e) =>
                setGlobalConfig({
                  ...globalConfig,
                  apiEncryption: e.currentTarget.checked,
                })
              }
            />
          </Grid.Col>
        </Grid>
      </Paper>
    </WithSettingsTab>
  )
}

export default PlatformSettings
