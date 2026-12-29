import { FC } from 'react'
import GameDetailContent from './GameDetailContent'
import { GameDetailViewProps } from './types'

const MobileGameDetail: FC<GameDetailViewProps> = (props) => (
  <GameDetailContent {...props} showChallengesButton={false} showNotStartedMobileHint />
)

export default MobileGameDetail
