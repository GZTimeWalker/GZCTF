import { Button, Paper, SimpleGrid, Stack, Switch, TextInput, Title } from '@mantine/core'
import { mdiContentSaveOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { SwitchLabel } from '@Components/admin/SwitchLabel'
import { WithSettingsTab } from '@Components/admin/WithSettingsTab'
import { showErrorMsg } from '@Utils/Shared'
import { OnceSWRConfig, useCaptchaConfig } from '@Hooks/useConfig'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import api, { AccountPolicy } from '@Api'

const AccountSettings: FC = () => {
  const { data: configs, mutate } = api.admin.useAdminGetConfigs(OnceSWRConfig)
  const { mutate: mutateCaptchaConfig } = useCaptchaConfig()

  const [disabled, setDisabled] = useState(false)
  const [saving, setSaving] = useState(false)
  const [accountPolicy, setAccountPolicy] = useState<AccountPolicy | null | undefined>(configs?.accountPolicy)

  const { t } = useTranslation()

  useSyncOnChange([configs], () => {
    if (configs) {
      setAccountPolicy(configs.accountPolicy)
    }
  })

  const updateConfig = async () => {
    setDisabled(true)
    setSaving(true)

    try {
      const nextAccountPolicy: AccountPolicy = { ...accountPolicy }

      await api.admin.adminUpdateConfigs({ accountPolicy: nextAccountPolicy })
      await mutate((prev) => (prev ? { ...prev, accountPolicy: nextAccountPolicy } : prev), { revalidate: false })
      await mutate()
      await mutateCaptchaConfig()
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
            title={t('admin.content.settings.account.title')}
            style={{ flex: 1, minWidth: 0 }}
          >
            {t('admin.content.settings.account.title')}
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
        <Stack gap="md">
          <SimpleGrid cols={{ base: 1, sm: 2 }}>
            <Switch
              checked={accountPolicy?.allowRegister ?? true}
              disabled={disabled}
              label={SwitchLabel(
                t('admin.content.settings.account.allow_register.label'),
                t('admin.content.settings.account.allow_register.description')
              )}
              onChange={(e) =>
                setAccountPolicy({
                  ...accountPolicy,
                  allowRegister: e.currentTarget.checked,
                })
              }
            />
            <Switch
              checked={accountPolicy?.emailConfirmationRequired ?? false}
              disabled={disabled}
              label={SwitchLabel(
                t('admin.content.settings.account.email_confirmation_required.label'),
                t('admin.content.settings.account.email_confirmation_required.description')
              )}
              onChange={(e) =>
                setAccountPolicy({
                  ...accountPolicy,
                  emailConfirmationRequired: e.currentTarget.checked,
                })
              }
            />
            <Switch
              checked={accountPolicy?.activeOnRegister ?? true}
              disabled={disabled}
              label={SwitchLabel(
                t('admin.content.settings.account.auto_active.label'),
                t('admin.content.settings.account.auto_active.description')
              )}
              onChange={(e) =>
                setAccountPolicy({
                  ...accountPolicy,
                  activeOnRegister: e.currentTarget.checked,
                })
              }
            />
            <Switch
              checked={accountPolicy?.useCaptcha ?? false}
              disabled={disabled}
              label={SwitchLabel(
                t('admin.content.settings.account.use_captcha.label'),
                t('admin.content.settings.account.use_captcha.description')
              )}
              onChange={(e) =>
                setAccountPolicy({
                  ...accountPolicy,
                  useCaptcha: e.currentTarget.checked,
                })
              }
            />
          </SimpleGrid>
          <TextInput
            label={t('admin.content.settings.account.email_domain_list.label')}
            description={t('admin.content.settings.account.email_domain_list.description')}
            placeholder={t('admin.placeholder.settings.email_domain_list')}
            disabled={disabled}
            value={accountPolicy?.emailDomainList ?? ''}
            onChange={(e) => {
              setAccountPolicy({ ...accountPolicy, emailDomainList: e.currentTarget.value })
            }}
          />
        </Stack>
      </Paper>
    </WithSettingsTab>
  )
}

export default AccountSettings
