import { FC } from 'react'
import { AboutContent } from './AboutContent'
import { AboutMeta } from './types'

const MobileAbout: FC<AboutMeta> = (props) => <AboutContent {...props} numRows={4} mobile />

export default MobileAbout
