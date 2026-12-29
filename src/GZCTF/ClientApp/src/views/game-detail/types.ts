import { Dayjs } from 'dayjs'
import { RefObject } from 'react'
import { DetailedGameInfoModel, GameJoinModel, ParticipationStatus } from '@Api'

export interface GameDetailViewProps {
  numId: number
  game?: DetailedGameInfoModel
  status: ParticipationStatus
  startTime: Dayjs
  endTime: Dayjs
  started: boolean
  progress: number
  locale: string
  canSubmit: boolean
  teamRequire: boolean
  isGameOpenForJoin: boolean
  actionLabel?: string
  targetRef: RefObject<HTMLDivElement | null>
  onContentReady: () => void
  joinModalOpen: boolean
  onCloseJoinModal: () => void
  onSubmitJoin: (info: GameJoinModel) => Promise<void>
  onJoin: () => void
  onLeave: () => void
}

export interface GameDetailPlatformProps {
  showChallengesButton: boolean
  showNotStartedMobileHint: boolean
}
