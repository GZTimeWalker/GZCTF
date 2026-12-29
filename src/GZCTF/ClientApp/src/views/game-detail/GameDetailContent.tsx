import {
  Alert,
  Anchor,
  BackgroundImage,
  Badge,
  Button,
  Center,
  Container,
  Group,
  Stack,
  Text,
  Title,
  useMantineTheme,
} from '@mantine/core'
import { mdiAlertCircle, mdiCheck, mdiFlagOutline, mdiTimerSand } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, useEffect } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { Link } from 'react-router'
import { GameJoinModal } from '@Components/GameJoinModal'
import { GameProgress } from '@Components/GameProgress'
import { Markdown } from '@Components/MarkdownRenderer'
import { ParticipationStatus } from '@Api'
import classes from '@Styles/Banner.module.css'
import { GameDetailPlatformProps, GameDetailViewProps } from './types'

interface GameAlertProps {
  status: ParticipationStatus
  team: string
}

const GameAlert: FC<GameAlertProps> = ({ status, team }) => {
  const { t } = useTranslation()

  const GameAlertMap = new Map([
    [
      ParticipationStatus.Pending,
      {
        color: 'yellow',
        icon: mdiTimerSand,
        title: t('game.participation.alert.pending.title', { team }),
        content: t('game.participation.alert.pending.content'),
      },
    ],
    [ParticipationStatus.Accepted, null],
    [
      ParticipationStatus.Rejected,
      {
        color: 'red',
        icon: mdiAlertCircle,
        title: t('game.participation.alert.rejected.title'),
        content: t('game.participation.alert.rejected.content'),
      },
    ],
    [
      ParticipationStatus.Suspended,
      {
        color: 'red',
        icon: mdiAlertCircle,
        title: t('game.participation.alert.suspended.title', { team }),
        content: t('game.participation.alert.suspended.content'),
      },
    ],
    [ParticipationStatus.Unsubmitted, null],
  ])

  const data = GameAlertMap.get(status)
  if (data) {
    return (
      <Alert color={data.color} icon={<Icon path={data.icon} />} title={data.title}>
        {data.content}
      </Alert>
    )
  }
  return null
}

const GameDetailContent: FC<GameDetailViewProps & GameDetailPlatformProps> = ({
  numId,
  game,
  status,
  startTime,
  endTime,
  started,
  progress,
  locale,
  canSubmit,
  teamRequire,
  isGameOpenForJoin,
  actionLabel,
  targetRef,
  onContentReady,
  joinModalOpen,
  onCloseJoinModal,
  onSubmitJoin,
  onJoin,
  onLeave,
  showChallengesButton,
  showNotStartedMobileHint,
}) => {
  const theme = useMantineTheme()
  const { t } = useTranslation()

  useEffect(() => {
    onContentReady()
  }, [onContentReady])

  const ControlButtons = (
    <>
      <Button disabled={!canSubmit} onClick={onJoin}>
        {actionLabel}
      </Button>
      {started && (
        <Button component={Link} to={`/games/${numId}/scoreboard`}>
          {t('game.button.scoreboard')}
        </Button>
      )}
      {(status === ParticipationStatus.Pending || status === ParticipationStatus.Rejected) && (
        <Button color="red" variant="outline" onClick={onLeave}>
          {t('game.button.leave')}
        </Button>
      )}
      {showChallengesButton && status === ParticipationStatus.Accepted && started && isGameOpenForJoin && (
        <Button component={Link} to={`/games/${numId}/challenges`}>
          {t('game.button.challenges')}
        </Button>
      )}
    </>
  )

  return (
    <>
      <div ref={targetRef} className={classes.root}>
        <Group wrap="nowrap" justify="space-between" w="100%" p={`0 ${theme.spacing.md}`} className={classes.container}>
          <Stack gap={6} className={classes.flexGrowAtSm}>
            <Group>
              <Badge variant="outline">
                {!game || game.limit === 0
                  ? t('game.tag.multiplayer')
                  : game.limit === 1
                    ? t('game.tag.individual')
                    : t('game.tag.limited', { count: game.limit })}
              </Badge>
              {game?.hidden && <Badge variant="outline">{t('game.tag.hidden')}</Badge>}
            </Group>
            <Stack gap={2}>
              <Title className={classes.title}>{game?.title}</Title>
              <Text size="sm" c="dimmed">
                <Trans i18nKey="game.content.joined_status" values={{ count: game?.teamCount ?? 0 }} />
              </Text>
            </Stack>
            <Group justify="space-between">
              <Stack gap={0}>
                <Text size="sm" className={classes.date}>
                  {t('game.content.start_time')}
                </Text>
                <Text size="sm" fw="bold" className={classes.date}>
                  {startTime.locale(locale).format('LLL')}
                </Text>
              </Stack>
              <Stack gap={0}>
                <Text size="sm" className={classes.date}>
                  {t('game.content.end_time')}
                </Text>
                <Text size="sm" fw="bold" className={classes.date}>
                  {endTime.locale(locale).format('LLL')}
                </Text>
              </Stack>
            </Group>
            <GameProgress percentage={progress} />
            <Group>{ControlButtons}</Group>
          </Stack>
          <BackgroundImage className={classes.banner} src={game?.poster ?? ''} radius="sm">
            <Center h="100%">
              {!game?.poster && <Icon path={mdiFlagOutline} size={4} color={theme.colors.gray[5]} />}
            </Center>
          </BackgroundImage>
        </Group>
      </div>
      <Container className={classes.content}>
        <Stack gap="xs" pb={100}>
          <GameAlert status={status} team={game?.teamName ?? ''} />
          {teamRequire && (
            <Alert
              color="yellow"
              icon={<Icon path={mdiAlertCircle} />}
              title={t('game.participation.alert.team_required.title')}
            >
              <Trans i18nKey="game.participation.alert.team_required.content">
                _
                <Anchor component={Link} size="sm" to="/teams">
                  _
                </Anchor>
                _
              </Trans>
            </Alert>
          )}
          {status === ParticipationStatus.Accepted && !started && (
            <Alert color="teal" icon={<Icon path={mdiCheck} />} title={t('game.participation.alert.not_started.title')}>
              {t('game.participation.alert.not_started.content', {
                team: game?.teamName ?? '',
              })}
              {showNotStartedMobileHint && t('game.participation.alert.not_started.mobile')}
            </Alert>
          )}
          <Markdown source={game?.content ?? ''} />
        </Stack>
        <GameJoinModal
          title={t('game.content.join.title')}
          opened={joinModalOpen}
          withCloseButton={false}
          onClose={onCloseJoinModal}
          onSubmitJoin={onSubmitJoin}
        />
      </Container>
    </>
  )
}

export default GameDetailContent
