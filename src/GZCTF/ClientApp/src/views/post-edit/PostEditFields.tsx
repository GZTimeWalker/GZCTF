import { Group, SimpleGrid, TagsInput, Text, Textarea, TextInput } from '@mantine/core'
import { Dispatch, FC, SetStateAction } from 'react'
import { useTranslation } from 'react-i18next'
import { MaxPostTitleLength } from '@Utils/Limits'
import { PostEditModel } from '@Api'

interface PostEditFieldsProps {
  post: PostEditModel
  setPost: Dispatch<SetStateAction<PostEditModel>>
  tags: string[]
  sideBySide: boolean
  contentRows: number
}

export const PostEditFields: FC<PostEditFieldsProps> = ({ post, setPost, tags, sideBySide, contentRows }) => {
  const { t } = useTranslation()

  const titlePart = (
    <>
      <TextInput
        label={t('post.label.title')}
        maxLength={MaxPostTitleLength}
        value={post.title ?? ''}
        onChange={(e) => setPost({ ...post, title: e.currentTarget.value })}
      />
      <TagsInput
        label={t('post.label.tag')}
        data={tags.map((o) => ({ value: o, label: o })) || []}
        placeholder={t('post.label.add_tag')}
        value={post?.tags ?? []}
        onChange={(values) => setPost({ ...post, tags: values })}
        clearable
      />
    </>
  )

  return (
    <>
      {sideBySide ? <SimpleGrid cols={2}>{titlePart}</SimpleGrid> : titlePart}
      <Textarea
        label={
          <Group gap="sm">
            <Text size="sm">{t('post.label.summary')}</Text>
            <Text size="xs" c="dimmed">
              {t('admin.content.markdown_support')}
            </Text>
          </Group>
        }
        autosize
        value={post.summary ?? ''}
        onChange={(e) => setPost({ ...post, summary: e.currentTarget.value })}
        minRows={5}
        maxRows={5}
      />
      <Textarea
        label={
          <Group gap="sm">
            <Text size="sm">{t('post.label.content')}</Text>
            <Text size="xs" c="dimmed">
              {t('admin.content.markdown_support')}
            </Text>
          </Group>
        }
        autosize
        value={post.content ?? ''}
        onChange={(e) => setPost({ ...post, content: e.currentTarget.value })}
        minRows={contentRows}
        maxRows={contentRows}
      />
    </>
  )
}
