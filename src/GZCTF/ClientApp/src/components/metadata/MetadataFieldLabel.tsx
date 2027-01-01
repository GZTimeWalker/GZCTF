import { Tooltip } from '@mantine/core'
import { mdiEyeOffOutline, mdiLockOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { MetadataMode } from '@Utils/Metadata'
import { UserMetadataField } from '@Api'

interface MetadataFieldLabelProps {
  field: UserMetadataField
  mode?: MetadataMode
  showFlags?: boolean
  showRequired?: boolean
}

export const MetadataFieldLabel: FC<MetadataFieldLabelProps> = ({
  field,
  mode = 'user',
  showFlags = true,
  showRequired = false,
}) => {
  const { t } = useTranslation()

  return (
    <span style={{ display: 'inline-flex', alignItems: 'center', gap: 4, maxWidth: '100%', minWidth: 0 }}>
      <span>{field.displayName}</span>
      {showRequired && field.required && (
        <span aria-hidden style={{ color: 'var(--mantine-color-error)' }}>
          *
        </span>
      )}
      {showFlags && mode === 'admin' && field.hidden && (
        <Tooltip label={t('metadata.tooltip.hidden')} withArrow>
          <span role="img" aria-label={t('metadata.tooltip.hidden')} style={{ display: 'inline-flex', flexShrink: 0 }}>
            <Icon path={mdiEyeOffOutline} size={0.65} />
          </span>
        </Tooltip>
      )}
      {showFlags && field.locked && (
        <Tooltip label={t('metadata.tooltip.locked')} withArrow>
          <span role="img" aria-label={t('metadata.tooltip.locked')} style={{ display: 'inline-flex', flexShrink: 0 }}>
            <Icon path={mdiLockOutline} size={0.65} />
          </span>
        </Tooltip>
      )}
    </span>
  )
}
