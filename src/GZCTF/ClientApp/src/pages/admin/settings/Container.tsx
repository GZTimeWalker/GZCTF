import { Button, NumberInput, Paper, SimpleGrid, Switch, Title } from '@mantine/core'
import { mdiContentSaveOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SwitchLabel } from '@Components/admin/SwitchLabel'
import { WithSettingsTab } from '@Components/admin/WithSettingsTab'
import { getInputNumber, showErrorMsg } from '@Utils/Shared'
import { OnceSWRConfig } from '@Hooks/useConfig'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import api, { ContainerPolicy } from '@Api'
import misc from '@Styles/Misc.module.css'

const ContainerSettings: FC = () => {
  const { data: configs, mutate } = api.admin.useAdminGetConfigs(OnceSWRConfig)

  const [disabled, setDisabled] = useState(false)
  const [saving, setSaving] = useState(false)
  const [containerPolicy, setContainerPolicy] = useState<ContainerPolicy | null | undefined>(configs?.containerPolicy)

  const { t } = useTranslation()

  useSyncOnChange([configs], () => {
    if (configs) {
      setContainerPolicy(configs.containerPolicy)
    }
  })

  const updateConfig = async () => {
    setDisabled(true)
    setSaving(true)

    try {
      const nextContainerPolicy: ContainerPolicy = { ...containerPolicy }

      await api.admin.adminUpdateConfigs({ containerPolicy: nextContainerPolicy })
      await mutate((prev) => (prev ? { ...prev, containerPolicy: nextContainerPolicy } : prev), {
        revalidate: false,
      })
      await mutate()
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
      setSaving(false)
    }
  }

  return (
    <WithSettingsTab
      isLoading={!configs}
      head={
        <>
          <Title
            order={2}
            lineClamp={1}
            title={t('admin.content.settings.container.title')}
            style={{ flex: 1, minWidth: 0 }}
          >
            {t('admin.content.settings.container.title')}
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
        <SimpleGrid cols={{ base: 1, sm: 2 }} className={misc.alignCenter}>
          <NumberInput
            label={t('admin.content.settings.container.default_lifetime.label')}
            description={t('admin.content.settings.container.default_lifetime.description')}
            placeholder="120"
            min={1}
            max={7200}
            disabled={disabled}
            value={containerPolicy?.defaultLifetime ?? 120}
            onChange={(e) => {
              const number = getInputNumber(e)
              if (isNaN(number)) return
              setContainerPolicy({ ...containerPolicy, defaultLifetime: number })
            }}
          />
          <NumberInput
            label={t('admin.content.settings.container.extension_duration.label')}
            description={t('admin.content.settings.container.extension_duration.description')}
            placeholder="120"
            min={1}
            max={7200}
            disabled={disabled}
            value={containerPolicy?.extensionDuration ?? 120}
            onChange={(e) => {
              const number = getInputNumber(e)
              if (isNaN(number)) return
              setContainerPolicy({ ...containerPolicy, extensionDuration: number })
            }}
          />
          <NumberInput
            label={t('admin.content.settings.container.renewal_window.label')}
            description={t('admin.content.settings.container.renewal_window.description')}
            placeholder="10"
            min={1}
            max={360}
            disabled={disabled}
            value={containerPolicy?.renewalWindow ?? 10}
            onChange={(e) => {
              const number = getInputNumber(e)
              if (isNaN(number)) return
              setContainerPolicy({ ...containerPolicy, renewalWindow: number })
            }}
          />
          <Switch
            checked={containerPolicy?.autoDestroyOnLimitReached ?? true}
            disabled={disabled}
            label={SwitchLabel(
              t('admin.content.settings.container.auto_destroy.label'),
              t('admin.content.settings.container.auto_destroy.description')
            )}
            onChange={(e) =>
              setContainerPolicy({
                ...containerPolicy,
                autoDestroyOnLimitReached: e.currentTarget.checked,
              })
            }
          />
        </SimpleGrid>
      </Paper>
    </WithSettingsTab>
  )
}

export default ContainerSettings
