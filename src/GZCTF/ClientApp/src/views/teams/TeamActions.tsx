import { Button } from '@mantine/core'
import { mdiAccountMultiplePlus, mdiHumanGreetingVariant } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { TeamsViewProps } from './types'

type TeamActionsProps = Pick<TeamsViewProps, 'onOpenJoin' | 'onOpenCreate'>

export const TeamActions: FC<TeamActionsProps> = ({ onOpenJoin, onOpenCreate }) => {
  const { t } = useTranslation()

  return (
    <>
      <Button leftSection={<Icon path={mdiHumanGreetingVariant} size={1} />} variant="outline" onClick={onOpenJoin}>
        {t('team.button.join')}
      </Button>
      <Button leftSection={<Icon path={mdiAccountMultiplePlus} size={1} />} variant="filled" onClick={onOpenCreate}>
        {t('team.button.create')}
      </Button>
    </>
  )
}
