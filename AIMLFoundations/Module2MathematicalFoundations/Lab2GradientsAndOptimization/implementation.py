"""Finite differences and gradient descent for differentiable objectives."""
import numpy as np


def numerical_gradient(f, w, h=1e-5):
    if h <= 0:
        raise ValueError("h must be positive")
    w = np.asarray(w, dtype=float)
    result = np.zeros_like(w)
    for i in range(w.size):
        step = np.zeros_like(w)
        step.flat[i] = h
        result.flat[i] = (f(w + step) - f(w - step)) / (2 * h)
    return result


def quadratic(w):
    x, y = w
    return (x - 3)**2 + 4 * (y + 1)**2


def quadratic_gradient(w):
    x, y = w
    return np.array([2 * (x - 3), 8 * (y + 1)])


def gradient_descent(f, grad, initial, learning_rate, steps=50):
    if learning_rate <= 0 or steps < 0:
        raise ValueError("Require positive learning rate and nonnegative steps")
    w = np.asarray(initial, dtype=float).copy()
    history = [w.copy()]
    losses = [float(f(w))]
    for _ in range(steps):
        w -= learning_rate * np.asarray(grad(w))
        history.append(w.copy())
        losses.append(float(f(w)))
        if not np.isfinite(losses[-1]):
            break
    return np.array(history), np.array(losses)
