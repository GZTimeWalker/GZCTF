import { Button, Group } from '@mantine/core'
import { mdiContentSaveOutline, mdiDeleteOutline, mdiFileCheckOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { PostEditViewProps } from './types'

type PostEditActionsProps = Pick<
  PostEditViewProps,
  'isNew' | 'canManage' | 'disabled' | 'onUpdate' | 'onRequestDelete' | 'onRequestGoto'
>

export const PostEditActions: FC<PostEditActionsProps> = ({
  isNew,
  canManage,
  disabled,
  onUpdate,
  onRequestDelete,
  onRequestGoto,
}) => {
  const { t } = useTranslation()

  return (
    <Group justify="right">
      {canManage && (
        <>
          <Button
            disabled={disabled}
            color="red"
            leftSection={<Icon path={mdiDeleteOutline} size={1} />}
            variant="outline"
            onClick={onRequestDelete}
          >
            {t('post.button.delete')}
          </Button>
          <Button
            disabled={disabled}
            leftSection={<Icon path={mdiFileCheckOutline} size={1} />}
            onClick={onRequestGoto}
          >
            {t('post.button.goto')}
          </Button>
        </>
      )}
      <Button disabled={disabled} leftSection={<Icon path={mdiContentSaveOutline} size={1} />} onClick={onUpdate}>
        {isNew ? t('post.button.new') : t('post.button.save')}
      </Button>
    </Group>
  )
}
