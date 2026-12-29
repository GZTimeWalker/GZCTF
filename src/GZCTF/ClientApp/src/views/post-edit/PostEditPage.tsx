import { Text } from '@mantine/core'
import { useModals } from '@mantine/modals'
import { showNotification } from '@mantine/notifications'
import { mdiCheck } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, lazy, Suspense, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useNavigate, useParams } from 'react-router'
import { PageLoading } from '@Components/PageLoading'
import { WithNavBar } from '@Components/WithNavbar'
import { WithRole } from '@Components/WithRole'
import { showErrorMsg } from '@Utils/Shared'
import { useIsMobile } from '@Utils/ThemeOverride'
import { useSyncOnChange } from '@Hooks/useSyncOnChange'
import api, { PostEditModel, Role } from '@Api'
import { PostEditViewProps } from './types'

const DesktopPostEdit = lazy(() => import('./DesktopPostEdit'))
const MobilePostEdit = lazy(() => import('./MobilePostEdit'))

const PostEditPage: FC = () => {
  const { postId } = useParams()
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

  const onRequestDelete = () => {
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

  const onRequestGoto = () => {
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
  }

  const viewProps: PostEditViewProps = {
    post,
    setPost,
    tags,
    disabled,
    isNew: postId === 'new',
    canManage: postId?.length === 8,
    onUpdate,
    onRequestDelete,
    onRequestGoto,
  }

  return (
    <WithNavBar minWidth={0} withHeader stickyHeader>
      <WithRole requiredRole={Role.Admin}>
        <Suspense fallback={<PageLoading />}>
          {isMobile ? <MobilePostEdit {...viewProps} /> : <DesktopPostEdit {...viewProps} />}
        </Suspense>
      </WithRole>
    </WithNavBar>
  )
}

export default PostEditPage
