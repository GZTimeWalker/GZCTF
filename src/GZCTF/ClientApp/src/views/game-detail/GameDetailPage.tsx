import { Stack, Text, useMantineTheme } from '@mantine/core'
import { useScrollIntoView } from '@mantine/hooks'
import { useModals } from '@mantine/modals'
import { showNotification } from '@mantine/notifications'
import { mdiCheck } from '@mdi/js'
import { Icon } from '@mdi/react'
import { FC, Suspense, lazy, useCallback, useEffect, useRef, useState } from 'react'
import { Trans, useTranslation } from 'react-i18next'
import { useNavigate, useParams } from 'react-router'
import { PageLoading } from '@Components/PageLoading'
import { WithNavBar } from '@Components/WithNavbar'
import { useLanguage } from '@Utils/I18n'
import { showErrorMsg } from '@Utils/Shared'
import { useIsMobile } from '@Utils/ThemeOverride'
import { getGameStatus, useGame } from '@Hooks/useGame'
import { usePageTitle } from '@Hooks/usePageTitle'
import { useTeams, useUser } from '@Hooks/useUser'
import api, { GameJoinModel, ParticipationStatus } from '@Api'
import { GameDetailViewProps } from './types'

const DesktopGameDetail = lazy(() => import('./DesktopGameDetail'))
const MobileGameDetail = lazy(() => import('./MobileGameDetail'))

const GameDetailPage: FC = () => {
  const { id } = useParams()
  const numId = parseInt(id ?? '-1')
  const navigate = useNavigate()

  const { game, error, mutate, status } = useGame(numId)

  const theme = useMantineTheme()

  const { startTime, endTime, finished, started, progress } = getGameStatus(game)

  const { locale } = useLanguage()

  const { user } = useUser()
  const { teams } = useTeams()

  const modals = useModals()
  const isMobile = useIsMobile()

  const { t } = useTranslation()

  usePageTitle(game?.title)

  useEffect(() => {
    if (error) {
      showErrorMsg(error, t)
      navigate('/games')
    }
  }, [error, navigate])

  const { scrollIntoView, targetRef } = useScrollIntoView<HTMLDivElement>()

  const [joinModalOpen, setJoinModalOpen] = useState(false)

  const didInitialScroll = useRef(false)
  const onContentReady = useCallback(() => {
    if (didInitialScroll.current) return
    didInitialScroll.current = true
    scrollIntoView({ alignment: 'center' })
  }, [scrollIntoView])

  const GameActionMap = new Map([
    [ParticipationStatus.Pending, t('game.participation.actions.pending')],
    [ParticipationStatus.Accepted, t('game.participation.actions.accepted')],
    [ParticipationStatus.Rejected, t('game.participation.actions.rejected')],
    [ParticipationStatus.Suspended, t('game.participation.actions.suspended')],
    [ParticipationStatus.Unsubmitted, t('game.participation.actions.unsubmitted')],
  ])

  const onSubmitJoin = async (info: GameJoinModel) => {
    try {
      if (!numId) return

      await api.game.gameJoinGame(numId, info)
      showNotification({
        color: 'teal',
        message: t('game.notification.joined'),
        icon: <Icon path={mdiCheck} size={1} />,
      })
      mutate()
    } catch (err) {
      return showErrorMsg(err, t)
    }
  }

  const onSubmitLeave = async () => {
    try {
      if (!numId) return
      await api.game.gameLeaveGame(numId)

      showNotification({
        color: 'teal',
        message: t('game.notification.left'),
        icon: <Icon path={mdiCheck} size={1} />,
      })
      mutate()
    } catch (err) {
      return showErrorMsg(err, t)
    }
  }

  // Allow join if game is not finished OR practice mode is enabled
  const isGameOpenForJoin = !finished || !!game?.practiceMode

  const canSubmit =
    (status === ParticipationStatus.Unsubmitted || status === ParticipationStatus.Rejected) &&
    isGameOpenForJoin &&
    user &&
    teams &&
    teams.length > 0

  const teamRequire =
    user && status === ParticipationStatus.Unsubmitted && isGameOpenForJoin && teams && teams.length === 0

  const onJoin = () =>
    modals.openConfirmModal({
      title: t('game.content.join.confirm'),
      children: (
        <Stack gap="xs">
          <Text size="sm">{t('game.content.join.content.0')}</Text>
          <Text size="sm">
            <Trans i18nKey="game.content.join.content.1" />
          </Text>
          <Text size="sm">
            <Trans i18nKey="game.content.join.content.2" />
          </Text>
        </Stack>
      ),
      onConfirm: () => setJoinModalOpen(true),
      confirmProps: { color: theme.primaryColor },
    })

  const onLeave = () =>
    modals.openConfirmModal({
      title: t('game.content.leave.confirm'),
      children: (
        <Stack gap="xs">
          <Text size="sm">{t('game.content.leave.content.0')}</Text>
          <Text size="sm">{t('game.content.leave.content.1')}</Text>
        </Stack>
      ),
      onConfirm: onSubmitLeave,
      confirmProps: { color: theme.primaryColor },
    })

  const actionLabel = !isGameOpenForJoin
    ? t('game.button.finished')
    : !user
      ? t('game.button.login_required')
      : GameActionMap.get(status)

  const viewProps: GameDetailViewProps = {
    numId,
    game,
    status,
    startTime,
    endTime,
    started,
    progress,
    locale,
    canSubmit: !!canSubmit,
    teamRequire: !!teamRequire,
    isGameOpenForJoin,
    actionLabel,
    targetRef,
    onContentReady,
    joinModalOpen,
    onCloseJoinModal: () => setJoinModalOpen(false),
    onSubmitJoin,
    onJoin,
    onLeave,
  }

  return (
    <WithNavBar width="100%" isLoading={!game} minWidth={0} withFooter>
      <Suspense fallback={<PageLoading />}>
        {isMobile ? <MobileGameDetail {...viewProps} /> : <DesktopGameDetail {...viewProps} />}
      </Suspense>
    </WithNavBar>
  )
}

export default GameDetailPage
