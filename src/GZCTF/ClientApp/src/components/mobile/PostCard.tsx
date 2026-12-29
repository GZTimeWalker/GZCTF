import { ActionIcon, Avatar, Box, Card, Group, Stack, Text, Title, useMantineTheme } from '@mantine/core'
import { mdiPencilOutline, mdiPinOffOutline, mdiPinOutline } from '@mdi/js'
import { Icon } from '@mdi/react'
import dayjs from 'dayjs'
import { FC, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { Link, useNavigate } from 'react-router'
import { Markdown } from '@Components/MarkdownRenderer'
import { PostCardProps } from '@Components/PostCard'
import { RequireRole } from '@Components/WithRole'
import { useLanguage } from '@Utils/I18n'
import { useUserRole } from '@Hooks/useUser'
import { Role } from '@Api'

export const MobilePostCard: FC<PostCardProps> = ({ post, onTogglePinned }) => {
  const { role } = useUserRole()
  const [disabled, setDisabled] = useState(false)

  const { t } = useTranslation()
  const { locale } = useLanguage()
  const navigate = useNavigate()
  const theme = useMantineTheme()

  return (
    <Card shadow="sm" p="sm">
      <Stack gap="xs">
        <Group justify="space-between" align="flex-start" wrap="nowrap" gap="xs">
          <Box onClick={() => navigate(`/posts/${post.id}`)} miw={0} style={{ flex: 1 }}>
            <Title order={3} pb={4} lineClamp={2} title={post.title}>
              <Text fw="bold" fz="h3" span c={theme.primaryColor}>
                {post.isPinned ? `${t('post.content.pinned')} ` : '>>> '}
              </Text>
              {post.title}
            </Title>
            <Box fz="sm">
              <Markdown source={post.summary} />
            </Box>
          </Box>
          {RequireRole(Role.Admin, role) && (
            <Group gap={2} wrap="nowrap" justify="flex-end">
              {onTogglePinned && (
                <ActionIcon size="lg" disabled={disabled} onClick={() => onTogglePinned(post, setDisabled)}>
                  {post.isPinned ? (
                    <Icon path={mdiPinOffOutline} size={0.8} />
                  ) : (
                    <Icon path={mdiPinOutline} size={0.8} />
                  )}
                </ActionIcon>
              )}
              <ActionIcon component={Link} to={`/posts/${post.id}/edit`} size="lg">
                <Icon path={mdiPencilOutline} size={0.8} />
              </ActionIcon>
            </Group>
          )}
        </Group>
        {post.tags && post.tags.length > 0 && (
          <Group gap="xs" justify="left">
            {post.tags.map((tag, idx) => (
              <Text key={idx} size="sm" fw="bold" span c={theme.primaryColor}>
                {`#${tag}`}
              </Text>
            ))}
          </Group>
        )}
        <Group gap={5} justify="left" wrap="nowrap" miw={0}>
          <Avatar alt="avatar" src={post.authorAvatar} size="sm">
            {post.authorName?.slice(0, 1) ?? 'A'}
          </Avatar>
          <Text fw={500} size="sm" truncate miw={0}>
            {t('post.content.metadata', {
              author: post.authorName ?? 'Anonym',
              date: dayjs(post.time).locale(locale).format('lll'),
            })}
          </Text>
        </Group>
      </Stack>
    </Card>
  )
}
