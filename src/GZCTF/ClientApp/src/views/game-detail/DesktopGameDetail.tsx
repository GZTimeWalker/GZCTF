import { FC } from 'react'
import GameDetailContent from './GameDetailContent'
import { GameDetailViewProps } from './types'

const DesktopGameDetail: FC<GameDetailViewProps> = (props) => (
  <GameDetailContent {...props} showChallengesButton showNotStartedMobileHint={false} />
)

export default DesktopGameDetail
