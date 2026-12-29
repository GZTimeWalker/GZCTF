import {
  alpha,
  Button,
  Group,
  SimpleGrid,
  Stack,
  TagsInput,
  Text,
  Textarea,
  TextInput,
  Title,
  useMantineColorScheme,
  useMantineTheme,
} from '@mantine/core'
import { useModals } from '@mantine/modals'
import { showNotification } from '@mantine/notifications'
import { mdiCheck, mdiContentSaveOutline, mdiDeleteOutline, mdiFileCheckOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate, useParams } from 'react-router'
import { WithNavBar } from '@Components/WithNavbar'
import { WithRole } from '@Components/WithRole'
import { MaxPostTitleLength } from '@Utils/Limits'
import { showErrorMsg } from '@Utils/Shared'
import { useIsMobile } from '@Utils/ThemeOverride'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import api, { PostEditModel, Role } from '@Api'

const PostEdit: FC = () => {
  const { postId } = useParams()
  const theme = useMantineTheme()
  const navigate = useNavigate()

  const { t } = useTranslation()

  useEffect(() => {
    if (postId?.length !== 8 && postId !== 'new') {
      navigate('/404')
      return
    }
  }, [postId, navigate])

  const { data: curPost } = api.info.useInfoGetPost(
    postId ?? '',
    {
      refreshInterval: 0,
      revalidateOnFocus: false,
      shouldRetryOnError: false,
    },
    postId?.length === 8
  )

  const [post, setPost] = useState<PostEditModel>({
    title: curPost?.title ?? '',
    content: curPost?.content ?? '',
    summary: curPost?.summary ?? '',
    isPinned: curPost?.isPinned,
    tags: curPost?.tags ?? [],
  })

  const [tags, setTags] = useState<string[]>(curPost?.tags ?? [])
  const [disabled, setDisabled] = useState(false)

  const modals = useModals()

  const isMobile = useIsMobile()
  const { colorScheme } = useMantineColorScheme()

  const onUpdate = async () => {
    if (postId === 'new') {
      setDisabled(true)

      try {
        const res = await api.edit.editAddPost(post)
        api.info.mutateInfoGetLatestPosts()
        api.info.mutateInfoGetPosts()
        showNotification({
          color: 'teal',
          message: t('post.notification.created'),
          icon: <Icon path={mdiCheck} size={24} />,
        })
        navigate(`/posts/${res.data}/edit`)
      } catch (e) {
        showErrorMsg(e, t)
      } finally {
        setDisabled(false)
      }
    } else if (postId?.length === 8) {
      setDisabled(true)

      try {
        // Temporary workaround for an issue where posts could not be updated.
        // Ideally, the pin/unpin functionality should be handled by a separate API endpoint.
        const { isPinned: _, ...postWithoutPin } = post

        const res = await api.edit.editUpdatePost(postId, postWithoutPin)
        api.info.mutateInfoGetPost(postId, res.data)
        api.info.mutateInfoGetLatestPosts()
        api.info.mutateInfoGetPosts()
        showNotification({
          color: 'teal',
          message: t('post.notification.saved'),
          icon: <Icon path={mdiCheck} size={24} />,
        })
      } catch (e) {
        showErrorMsg(e, t)
      } finally {
        setDisabled(false)
      }
    }
  }

  const onDelete = async () => {
    if (!postId) return
    setDisabled(true)

    try {
      await api.edit.editDeletePost(postId)
      api.info.mutateInfoGetPosts()
      api.info.mutateInfoGetLatestPosts()
      navigate('/posts')
    } catch (e) {
      showErrorMsg(e, t)
    } finally {
      setDisabled(false)
    }
  }

  useSyncOnChange([curPost], () => {
    if (!curPost) return

    setPost({
      title: curPost.title,
      content: curPost.content,
      summary: curPost.summary,
      isPinned: curPost.isPinned,
      tags: curPost.tags ?? [],
    })
    setTags(curPost.tags ?? [])
  })

  // purely derived: the local draft differs from the persisted post
  const hasChanged =
    !!curPost &&
    (post.title !== curPost.title ||
      post.content !== curPost.content ||
      post.summary !== curPost.summary ||
      post.isPinned !== curPost.isPinned ||
      (post.tags?.some((tag) => !curPost?.tags?.includes(tag)) ?? false))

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
    <WithNavBar minWidth={0} withHeader stickyHeader>
      <WithRole requiredRole={Role.Admin}>
        <Stack mt={isMobile ? 25 : 30}>
          <Group justify={isMobile ? 'right' : 'space-between'}>
            {!isMobile && (
              <Title order={1} c={alpha(colorScheme === 'dark' ? theme.colors.light[6] : theme.colors.gray[7], 0.5)}>
                {`> ${postId === 'new' ? t('post.button.new') : t('post.button.edit')}`}
              </Title>
            )}
            <Group justify="right">
              {postId?.length === 8 && (
                <>
                  <Button
                    disabled={disabled}
                    color="red"
                    leftSection={<Icon path={mdiDeleteOutline} size={1} />}
                    variant="outline"
                    onClick={() =>
                      modals.openConfirmModal({
                        title: t('post.button.delete'),
                        children: (
                          <Text size="sm">
                            {t('post.content.delete', {
                              title: curPost?.title,
                            })}
                          </Text>
                        ),
                        onConfirm: onDelete,
                        confirmProps: { color: 'red' },
                      })
                    }
                  >
                    {t('post.button.delete')}
                  </Button>
                  <Button
                    disabled={disabled}
                    leftSection={<Icon path={mdiFileCheckOutline} size={1} />}
                    onClick={() => {
                      if (hasChanged) {
                        modals.openConfirmModal({
                          title: t('post.content.updated.title'),
                          children: <Text size="sm">{t('post.content.updated.content')}</Text>,
                          onConfirm: () => {
                            onUpdate()
                            navigate(`/posts/${postId}`)
                          },
                        })
                      } else {
                        navigate(`/posts/${postId}`)
                      }
                    }}
                  >
                    {t('post.button.goto')}
                  </Button>
                </>
              )}
              <Button
                disabled={disabled}
                leftSection={<Icon path={mdiContentSaveOutline} size={1} />}
                onClick={onUpdate}
              >
                {postId === 'new' ? t('post.button.new') : t('post.button.save')}
              </Button>
            </Group>
          </Group>
          {isMobile ? titlePart : <SimpleGrid cols={2}>{titlePart}</SimpleGrid>}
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
            minRows={isMobile ? 14 : 16}
            maxRows={isMobile ? 14 : 16}
          />
        </Stack>
      </WithRole>
    </WithNavBar>
  )
}

export default PostEdit
