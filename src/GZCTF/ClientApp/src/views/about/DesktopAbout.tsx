import { FC } from 'react'
import { AboutContent } from './AboutContent'
import { AboutMeta } from './types'

const DesktopAbout: FC<AboutMeta> = (props) => <AboutContent {...props} numRows={3} />

export default DesktopAbout
