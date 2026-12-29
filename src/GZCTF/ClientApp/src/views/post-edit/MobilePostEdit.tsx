import { Group, Stack } from '@mantine/core'
import { FC } from 'react'
import { PostEditActions } from './PostEditActions'
import { PostEditFields } from './PostEditFields'
import { PostEditViewProps } from './types'

const MobilePostEdit: FC<PostEditViewProps> = ({
  post,
  setPost,
  tags,
  disabled,
  isNew,
  canManage,
  onUpdate,
  onRequestDelete,
  onRequestGoto,
}) => (
  <Stack mt={25}>
    <Group justify="right">
      <PostEditActions
        isNew={isNew}
        canManage={canManage}
        disabled={disabled}
        onUpdate={onUpdate}
        onRequestDelete={onRequestDelete}
        onRequestGoto={onRequestGoto}
      />
    </Group>
    <PostEditFields post={post} setPost={setPost} tags={tags} sideBySide={false} contentRows={14} />
  </Stack>
)

export default MobilePostEdit
