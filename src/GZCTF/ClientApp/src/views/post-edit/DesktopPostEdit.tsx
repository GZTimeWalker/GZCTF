import { alpha, Group, Stack, Title, useMantineColorScheme, useMantineTheme } from '@mantine/core'
import { FC } from 'react'
import { useTranslation } from 'react-i18next'
import { PostEditActions } from './PostEditActions'
import { PostEditFields } from './PostEditFields'
import { PostEditViewProps } from './types'

const DesktopPostEdit: FC<PostEditViewProps> = ({
  post,
  setPost,
  tags,
  disabled,
  isNew,
  canManage,
  onUpdate,
  onRequestDelete,
  onRequestGoto,
}) => {
  const theme = useMantineTheme()
  const { colorScheme } = useMantineColorScheme()
  const { t } = useTranslation()

  return (
    <Stack mt={30}>
      <Group justify="space-between">
        <Title order={1} c={alpha(colorScheme === 'dark' ? theme.colors.light[6] : theme.colors.gray[7], 0.5)}>
          {`> ${isNew ? t('post.button.new') : t('post.button.edit')}`}
        </Title>
        <PostEditActions
          isNew={isNew}
          canManage={canManage}
          disabled={disabled}
          onUpdate={onUpdate}
          onRequestDelete={onRequestDelete}
          onRequestGoto={onRequestGoto}
        />
      </Group>
      <PostEditFields post={post} setPost={setPost} tags={tags} sideBySide contentRows={16} />
    </Stack>
  )
}

export default DesktopPostEdit
