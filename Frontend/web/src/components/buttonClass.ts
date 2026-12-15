import styles from './Button.module.css'

/** Button look for links that act as buttons (navigation). */
export const buttonClass = (variant: 'primary' | 'secondary' = 'primary') => `${styles.button} ${styles[variant]}`
